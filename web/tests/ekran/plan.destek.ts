import type { Page } from "@playwright/test";
import { type SahteArkaUc, type SahteBugun, gunSonra, istGunu } from "../destek/sahte-arka-uc";
import { hazirla } from "./bugun.destek";

/**
 * Plan testleri (W6): /forecast, /kmh ve /simulate/expense yanıtları backend biçiminde. Tahmin günleri buradaki basit
 * modelle üretilir (gün sonu = başlangıç + olaylar − günlük değişken harcama); sayılar test verisi, iş kuralı backend'de.
 */
export const HA = "ac000000-0000-4000-8000-000000000001";
export const HB = "ac000000-0000-4000-8000-000000000002";
const bugun = () => istGunu();
export const gun = (n: number) => gunSonra(bugun(), n);
export const NO_INCOME = "Düzenli gelir bulunamadı; gelecek gelirler tahmine girmedi.";

export type Senaryo = "hesapEksi" | "hepsiArti" | "toplamEksi" | "egilim" | "eksikli";

interface Hesap {
  id: string;
  ad: string;
  banka: string;
  bakiye: number;
  kmh: boolean;
  gunluk: number;
}
interface Olay {
  gun: number;
  hesap: string | null;
  tutar: number;
  tur: string;
  ad: string;
  tahmini?: number;
}

function kur(s: Senaryo): {
  hesaplar: Hesap[];
  olaylar: (n: number) => Olay[];
} {
  const A: Hesap = {
    id: HA,
    ad: "Vadesiz TL",
    banka: "Ege Bank",
    bakiye: 40_000,
    kmh: false,
    gunluk: 150,
  };
  const B: Hesap = {
    id: HB,
    ad: "Esnek Hesap",
    banka: "Marmara Bank",
    bakiye: 1_500,
    kmh: true,
    gunluk: 0,
  };
  const kira = (n: number) =>
    Array.from({ length: Math.ceil(n / 30) }, (_, m) => 20 + 30 * m)
      .filter((d) => d <= n)
      .map((d) => ({
        gun: d,
        hesap: HA,
        tutar: -12_000,
        tur: "expense",
        ad: "Kira",
      }));
  const kart = {
    gun: 6,
    hesap: HB,
    tutar: -8_240,
    tur: "card",
    ad: "Bonus Kart: kesinleşmiş ekstrenin kalan borcu 8.240,00 TL",
  };
  switch (s) {
    case "hepsiArti":
      return { hesaplar: [{ ...A, gunluk: 50 }, B], olaylar: () => [] };
    case "toplamEksi":
      return {
        hesaplar: [{ ...A, bakiye: 3_000 }, B],
        olaylar: (n) => [kart, ...kira(n)],
      };
    case "egilim":
      return { hesaplar: [A, { ...B, gunluk: 100 }], olaylar: () => [] };
    case "eksikli":
      return {
        hesaplar: [{ ...A, bakiye: 12_000, gunluk: 0 }, B],
        olaylar: () => [
          kart,
          {
            gun: 10,
            hesap: HA,
            tutar: -9_000,
            tur: "expense",
            ad: "Okul taksiti",
          },
        ],
      };
    default:
      return { hesaplar: [A, B], olaylar: (n) => [kart, ...kira(n)] };
  }
}

const yuvarla = (x: number) => Math.round(x * 100) / 100;

/** ForecastDto (backend biçimi). */
export function tahmin(n: number, s: Senaryo = "hesapEksi", o: { notlar?: string[]; hesaplar?: "yok" } = {}): Record<string, unknown> {
  const { hesaplar, olaylar } = kur(s);
  if (o.hesaplar === "yok")
    return {
      from: bugun(),
      to: gun(n),
      startBalance: 0,
      accounts: [],
      days: [],
      events: [],
      lowest: 0,
      lowestDate: bugun(),
      firstNegative: null,
      risks: [],
      transfers: [],
      notes: [],
      explanation: "TL vadesiz hesap yok.",
      knownRisks: [],
    };
  const ev = olaylar(n);
  const bakiye = new Map(hesaplar.map((h) => [h.id, h.bakiye]));
  const days: {
    date: string;
    total: number;
    unattributed: number;
    accounts: { accountId: string; balance: number }[];
  }[] = [];
  for (let k = 0; k <= n; k++) {
    for (const h of hesaplar) {
      let b = bakiye.get(h.id)! - (k > 0 ? h.gunluk : 0);
      for (const e of ev) if (e.gun === k && e.hesap === h.id) b += e.tutar;
      bakiye.set(h.id, b);
    }
    const accounts = hesaplar.map((h) => ({
      accountId: h.id,
      balance: yuvarla(bakiye.get(h.id)!),
    }));
    days.push({
      date: gun(k),
      total: yuvarla(accounts.reduce((t, a) => t + a.balance, 0)),
      unattributed: 0,
      accounts,
    });
  }
  const low = days.reduce((m, d) => (d.total < m.total ? d : m), days[0]!);
  const firstNegative = days.find((d) => d.total < 0)?.date ?? null;
  const hesapEn = (id: string) => days.reduce((m, d) => (bal(d, id) < bal(m, id) ? d : m), days[0]!);
  const ilkEksi = (id: string) => days.find((d) => bal(d, id) < 0)?.date ?? null;
  const risks = hesaplar
    .filter((h) => ilkEksi(h.id))
    .map((h) => {
      const l = hesapEn(h.id);
      return {
        accountId: h.id,
        name: h.ad,
        bankName: h.banka,
        kind: h.kmh ? "kmh_risk" : "payment_failure",
        firstNegative: ilkEksi(h.id),
        lowest: bal(l, h.id),
        lowestDate: l.date,
        kmhInterest: h.kmh ? 120.5 : 0,
        text: h.kmh
          ? `${h.ad} ${tr(ilkEksi(h.id)!)} tarihinde eksiye düşüyor; en düşük ${tl(bal(l, h.id))} TL (${tr(l.date)}). KMH limitin yeterse tahmini faiz 120,50 TL; yetmezse ödeme gerçekleşmeyebilir.`
          : `${h.ad} ${tr(ilkEksi(h.id)!)} tarihinde eksiye düşüyor; KMH yok, ödeme başarısız olabilir.`,
      };
    });
  const knownRisks =
    s === "egilim"
      ? []
      : risks
          .filter((r) => r.accountId === HB)
          .map((r) => ({
            accountId: r.accountId,
            name: r.name,
            firstNegative: r.firstNegative,
            rescued: s !== "eksikli",
          }));
  const transfers = s === "hesapEksi" || s === "eksikli" ? [aktarim(s, days)] : [];
  return {
    from: bugun(),
    to: gun(n),
    startBalance: hesaplar.reduce((t, h) => t + h.bakiye, 0),
    accounts: hesaplar.map((h) => ({
      accountId: h.id,
      name: h.ad,
      bankName: h.banka,
      balance: h.bakiye,
      hasKmh: h.kmh,
      variableDaily: h.gunluk,
    })),
    days,
    lowest: low.total,
    lowestDate: low.date,
    firstNegative,
    risks,
    knownRisks,
    transfers,
    events: ev.map((e) => ({
      date: gun(e.gun),
      accountId: e.hesap,
      amount: e.tutar,
      kind: e.tur,
      label: e.ad,
      estimated: e.tahmini ?? 0,
    })),
    notes: o.notlar ?? [NO_INCOME],
    explanation: `Başlangıç: TL vadesiz hesapların bakiyesi ${tl(hesaplar.reduce((t, h) => t + h.bakiye, 0))} TL (KMH limiti nakit sayılmaz). Değişken harcama son 90 günün günlük ortalaması.`,
  };
}

function bal(d: { accounts: { accountId: string; balance: number }[] }, id: string) {
  return d.accounts.find((a) => a.accountId === id)!.balance;
}
const tr = (g: string) => `${g.slice(8, 10)}.${g.slice(5, 7)}.${g.slice(0, 4)}`;
const tl = (x: number) =>
  new Intl.NumberFormat("tr-TR", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(x);

function aktarim(s: Senaryo, days: { date: string; accounts: { accountId: string; balance: number }[] }[]) {
  const tutar = s === "eksikli" ? 2_000 : 7_740;
  const eksik = s === "eksikli" ? 4_740 : 0;
  const enAz = (id: string, ofset: number) => days.reduce((m, d) => (bal(d, id) + ofset < bal(m, id) + ofset ? d : m), days[0]!);
  const b = (id: string, rol: string, ofset: number, ad: string, banka: string, bugunku: number) => {
    const w = enAz(id, 0);
    const v = enAz(id, ofset);
    return {
      accountId: id,
      name: ad,
      bankName: banka,
      role: rol,
      today: bugunku,
      lowestWithout: bal(w, id),
      lowestWithoutDate: w.date,
      lowestWith: yuvarla(bal(v, id) + ofset),
      lowestWithDate: v.date,
    };
  };
  const adim = `${tr(gun(6))} tarihinden önce Ege Bank Vadesiz TL hesabından ${tl(tutar)} TL'yi FAST ile Marmara Bank Esnek Hesap hesabına aktar.`;
  return {
    accountId: HB,
    accountName: "Esnek Hesap",
    before: gun(6),
    needed: 7_740,
    amount: tutar,
    shortfall: eksik,
    steps: [
      {
        accountId: HA,
        accountName: "Vadesiz TL",
        bankName: "Ege Bank",
        amount: tutar,
        transfer: true,
        text: adim,
      },
    ],
    text:
      `Esnek Hesap ${tr(gun(6))} tarihinde eksiye düşmesin diye ${tl(tutar)} TL aktar.` +
      (eksik ? ` Kalan ${tl(eksik)} TL için başka hesaplarında yeterli para yok.` : ""),
    balances: [
      b(HB, "target", tutar, "Esnek Hesap", "Marmara Bank", 1_500),
      b(HA, "source", -tutar, "Vadesiz TL", "Ege Bank", s === "eksikli" ? 12_000 : 40_000),
    ],
  };
}

// ---------------------------------------------------------------- simülasyon

export function simulasyon(
  g: {
    amount: number;
    type: string;
    installments: number | null;
    startDate: string | null;
  },
  o: Record<string, unknown> = {},
) {
  const n = g.type === "installment" ? (g.installments ?? 1) : 1;
  const ay = (k: number) => {
    const d = new Date(`${bugun()}T00:00:00Z`);
    return {
      year: new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + k, 1)).getUTCFullYear(),
      month: new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth() + k, 1)).getUTCMonth() + 1,
    };
  };
  const months = Array.from({ length: Math.max(3, n) }, (_, k) => ({
    ...ay(k),
    reliability: k < 3 ? "estimate" : "rough",
    lowestBefore: 30_000 - k * 1_000,
    lowestAfter: 30_000 - k * 1_000 - (k + 1) * (g.amount / n),
    expense: k < n ? g.amount / n : 0,
    risky: false,
    riskyBefore: false,
  }));
  return {
    status: "ok",
    type: g.type,
    amount: g.amount,
    installments: g.installments,
    startDate: g.startDate ?? bugun(),
    card:
      g.type === "installment"
        ? {
            cardId: "ca7d0000-0000-4000-8000-000000000001",
            bankName: "Marmara Bank",
            cardName: "Bonus Kart",
            sonNo: "4821",
            statementDate: gun(21),
            dueDate: gun(31),
            interestFreeDays: 31,
            availableLimit: 27_600,
            limitSource: "bank",
            limitAfter: 27_600 - g.amount,
            utilizationAfter: 0.5,
            highUtilization: false,
            reason: "31 gün faizsiz, harcamadan sonra kalan limit bankadan.",
            notes: [],
          }
        : null,
    cardReason: g.type === "installment" ? "31 gün faizsiz, harcamadan sonra kalan limit bankadan." : null,
    payments: Array.from({ length: n }, (_, k) => ({
      date: gun(31 + 30 * k),
      accountId: HA,
      amount: -(g.amount / n),
      kind: "simulated",
      label: n > 1 ? `Simülasyon: Bonus Kart taksit ${k + 1}/${n}` : "Simülasyon: tek seferlik harcama",
      estimated: 0,
    })),
    before: {
      lowest: 16_760,
      lowestDate: gun(30),
      firstNegative: null,
      dailyLimit: 1_200,
      deficit: 0,
      risks: [],
      knownRisks: [],
    },
    after: {
      lowest: 16_760 - g.amount / n,
      lowestDate: gun(30),
      firstNegative: null,
      dailyLimit: 1_150,
      deficit: 0,
      risks: [],
      knownRisks: [],
    },
    lowestChange: -(g.amount / n),
    months,
    riskyMonths: [],
    notes: n > 1 ? ["Taksitte toplam tutar girdiğiniz değerdir (vade farkı varsa dahil edin); otomatik vade farkı eklenmez."] : [],
    explanation: "Harcama sonrası en düşük bakiye ve günlük limit.",
    verdict: "can",
    verdictReason: "none",
    verdictText: "Kaldırırsın: tahmin boyunca bakiyen güvenlik payının (1.000,00 TL) üstünde kalıyor.",
    ...o,
  };
}

// ---------------------------------------------------------------- KMH

export function kmhHesabi(o: Record<string, unknown> = {}): Record<string, unknown> {
  const donem = (ay: number, gunSayisi: number, actual: number | null, total: number) => ({
    estimate: {
      from: gun(-30 * ay - 29),
      to: gun(-30 * ay),
      negativeDays: gunSayisi,
      averageNegative: 420,
      monthlyRate: 0.0425,
      interest: total * 0.77,
      taxes: total * 0.23,
      total,
      approximate: false,
      note: null,
    },
    actualInterest: actual === null ? null : actual * 0.77,
    actualTaxes: actual === null ? null : actual * 0.23,
    actual,
  });
  return {
    accountId: HB,
    bankName: "Marmara Bank",
    accountName: "Esnek Hesap",
    balance: 1_500,
    kmhUsed: 0,
    inKmh: false,
    current: {
      from: gun(-28),
      to: bugun(),
      negativeDays: 0,
      averageNegative: 0,
      monthlyRate: 0.0425,
      interest: 0,
      taxes: 0,
      total: 0,
      approximate: false,
      note: null,
    },
    history: [donem(1, 28, 22.76, 22.4), donem(2, 29, null, 22.59), donem(3, 0, null, 0)],
    paid: {
      from: gun(-365),
      to: bugun(),
      interest: 172.3,
      taxes: 51.7,
      total: 224.0,
      source: "bank",
      approximate: false,
    },
    rescue: null,
    approximateReason: null,
    explanation: "Gün sonu eksi bakiyeler bankanın son tahakkukundan bugüne.",
    negativeStreakDays: 0,
    ...o,
  };
}

export function kmhSimdi(): Record<string, unknown> {
  return kmhHesabi({
    balance: -4_200,
    kmhUsed: 4_200,
    inKmh: true,
    negativeStreakDays: 9,
    current: {
      from: gun(-9),
      to: bugun(),
      negativeDays: 9,
      averageNegative: 4_100,
      monthlyRate: 0.0425,
      interest: 52.27,
      taxes: 15.68,
      total: 67.95,
      approximate: false,
      note: null,
    },
    rescue: {
      kind: "transfer",
      recommendationId: "kr000000-0000-4000-8000-000000000001",
      transfer: 4_200,
      horizon: gun(21),
      days: 21,
      horizonAssumed: true,
      interestIfNothing: 158.55,
      gain: 158.55,
      steps: [
        {
          accountId: HA,
          accountName: "Vadesiz TL",
          bankName: "Ege Bank",
          amount: 4_200,
          fast: true,
          text: "Ege Bank Vadesiz TL hesabından 4.200,00 TL'yi FAST ile Marmara Bank Esnek Hesap hesabına aktar.",
        },
      ],
      explanation: "4.200,00 TL aktarırsan gelir bulunamadığı için varsayılan 30 güne kadar yaklaşık 158,55 TL faizden kurtulursun.",
    },
  });
}

/** Hazırla + plan verisi; /plan açılır. */
export async function planAc(
  page: Page,
  o: {
    adres?: string;
    senaryo?: Senaryo;
    veri?: (b: SahteBugun, a: SahteArkaUc) => void;
    bekle?: boolean;
  } = {},
) {
  const a = await hazirla(page, {
    veri: (b, a) => {
      b.tahmin = (n) => tahmin(n, o.senaryo ?? "hesapEksi");
      b.simulasyon = (g) => simulasyon(g);
      b.kmh = { ...b.kmh, pastUse: [kmhHesabi()], paidTotal: 224.0 };
      a.banka.veri.accounts = [];
      o.veri?.(b, a);
    },
  });
  await page.goto(o.adres ?? "/plan");
  if (o.bekle !== false) await page.locator("[data-plan-grafik], [data-plan-bos]").first().waitFor();
  return a;
}
