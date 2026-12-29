import type { components } from "./api/sema";
import { sayi, tarih, tutar } from "./bicim";

/**
 * Uyarıların istemci tarafı: sıralama, öne çıkan, payload'dan gösterilecek alanlar. Payload biçimleri
 * api/src/FinCopilot.Application/Alerts/Alerts.cs (AlertRules) ve Consents/ConsentMaintenance.cs'ten; JSON camelCase.
 * Bilinmeyen tip ya da eksik alan ekranı bozmaz: yalnız okunabilen alanlar gösterilir, tanınmayan tipte yalnız başlık.
 * Metinler (text, explanation, steps) backend'in yazdığı gibi gösterilir; tutarlar alanın kendisi (hesap yok).
 */
export type Uyari = components["schemas"]["AlertDto"];

const ONEM: Record<string, number> = { critical: 3, warning: 2, info: 1 };

/** critical ve warning "Şimdi ilgilen"; info (ve tanınmayan şiddet) "Bilgi". */
export function riskMi(u: Pick<Uyari, "severity">): boolean {
  return u.severity === "critical" || u.severity === "warning";
}

const zaman = (u: Uyari) => Date.parse(u.escalatedAt ?? u.createdAt) || 0;

/** En yüksek şiddet önce, eşitse en yeni (yükselme anı, yoksa oluşma). */
export function uyariSirala(liste: readonly Uyari[]): Uyari[] {
  return [...liste].sort((a, b) => (ONEM[b.severity] ?? 0) - (ONEM[a.severity] ?? 0) || zaman(b) - zaman(a));
}

/** Bugün: öne çıkan bir uyarı + en çok iki diğeri (mobilde yalnız sayı). Kapanmışlar sayılmaz. */
export function oneCikanlar(liste: readonly Uyari[], digerSiniri = 2): { one: Uyari | null; digerleri: Uyari[]; digerSayisi: number } {
  const acik = uyariSirala(liste.filter((u) => !u.resolvedAt));
  return { one: acik[0] ?? null, digerleri: acik.slice(1, 1 + digerSiniri), digerSayisi: Math.max(0, acik.length - 1) };
}

/** Uyarılar ekranının üç bölümü. */
export function bolumle(liste: readonly Uyari[]): { simdi: Uyari[]; bilgi: Uyari[]; kapanan: Uyari[] } {
  const sirali = uyariSirala(liste);
  return {
    simdi: sirali.filter((u) => !u.resolvedAt && riskMi(u)),
    bilgi: sirali.filter((u) => !u.resolvedAt && !riskMi(u)),
    kapanan: [...liste.filter((u) => u.resolvedAt)].sort((a, b) => Date.parse(b.resolvedAt!) - Date.parse(a.resolvedAt!)),
  };
}

// ---------------------------------------------------------------- payload okuma

type Nesne = Record<string, unknown>;
const nesne = (v: unknown): Nesne | null => (v && typeof v === "object" && !Array.isArray(v) ? (v as Nesne) : null);
const metin = (o: Nesne | null, k: string) => (o && typeof o[k] === "string" && (o[k] as string).trim() ? (o[k] as string) : null);
const sayiAl = (o: Nesne | null, k: string) => (o && typeof o[k] === "number" && Number.isFinite(o[k]) ? (o[k] as number) : null);
const metinler = (o: Nesne | null, k: string) =>
  o && Array.isArray(o[k]) ? (o[k] as unknown[]).filter((x): x is string => typeof x === "string" && !!x.trim()) : [];
const gun = (o: Nesne | null, k: string) => {
  const v = metin(o, k);
  return v && /^\d{4}-\d{2}-\d{2}/.test(v) ? v.slice(0, 10) : null;
};

export interface UyariBolumu {
  metin: string | null;
  adimlar: string[];
}

export interface UyariIcerigi {
  /** Metin + adımlar (backend'in yazdığı gibi), sırayla. */
  bolumler: UyariBolumu[];
  /** Ad → biçimlenmiş değer. */
  ayrintilar: { ad: string; deger: string }[];
}

function ayrinti(liste: { ad: string; deger: string }[], ad: string, deger: string | null) {
  if (deger) liste.push({ ad, deger });
}

const tl = (v: number | null) => (v === null ? null : tutar(v));
const gunAy = (v: string | null) => (v ? tarih(v, "gunAy") : null);

export function uyariIcerigi(u: Pick<Uyari, "type" | "payload">): UyariIcerigi {
  const p = nesne(u.payload as unknown);
  const bolumler: UyariBolumu[] = [];
  const ayrintilar: { ad: string; deger: string }[] = [];
  const bolum = (m: string | null, a: string[] = []) => {
    if (m || a.length) bolumler.push({ metin: m, adimlar: a });
  };

  switch (u.type) {
    case "card_due_insufficient": {
      bolum(metin(p, "explanation"), metinler(p, "steps"));
      ayrinti(ayrintilar, "Son ödeme", gunAy(gun(p, "dueDate")));
      ayrinti(ayrintilar, "Kalan borç", tl(sayiAl(p, "remainingDebt")));
      ayrinti(ayrintilar, "Ödenebilen", tl(sayiAl(p, "payAmount")));
      const eksik = sayiAl(p, "shortfall");
      if (eksik && eksik > 0) ayrinti(ayrintilar, "Eksik", tl(eksik));
      break;
    }
    case "negative_forecast": {
      bolum(metin(p, "text"));
      const aktarimlar = p && Array.isArray(p.transfers) ? p.transfers : [];
      for (const t of aktarimlar) {
        const o = nesne(t);
        bolum(metin(o, "text"), metinler(o, "steps"));
      }
      ayrinti(ayrintilar, "İlk eksi gün", gunAy(gun(p, "firstNegative")));
      const enDusuk = tl(sayiAl(p, "lowest"));
      const enDusukGun = gunAy(gun(p, "lowestDate"));
      ayrinti(ayrintilar, "En düşük bakiye", enDusuk && enDusukGun ? `${enDusuk} (${enDusukGun})` : enDusuk);
      break;
    }
    case "kmh_in_use": {
      bolum(metin(p, "explanation"));
      const kurtarma = nesne(p?.rescue);
      bolum(metin(kurtarma, "explanation"), metinler(kurtarma, "steps"));
      ayrinti(ayrintilar, "KMH borcu", tl(sayiAl(p, "debt")));
      const eksiGun = sayiAl(p, "negativeDays");
      ayrinti(ayrintilar, "Eksi gün", eksiGun === null ? null : `${sayi(eksiGun)} gün`);
      ayrinti(ayrintilar, "Tahmini faiz", tl(sayiAl(p, "interest")));
      ayrinti(ayrintilar, "Aktarımla kazanç", tl(sayiAl(kurtarma, "gain")));
      break;
    }
    case "subscription_price_increase": {
      ayrinti(ayrintilar, "Önceki tutar", tl(sayiAl(p, "oldAmount")));
      ayrinti(ayrintilar, "Yeni tutar", tl(sayiAl(p, "newAmount")));
      ayrinti(ayrintilar, "Yıllık etkisi", tl(sayiAl(p, "yearlyImpact")));
      ayrinti(ayrintilar, "Değiştiği gün", gunAy(gun(p, "changedAt")));
      break;
    }
    case "salary_missing": {
      ayrinti(ayrintilar, "Beklenen gün", gunAy(gun(p, "expectedDate")));
      ayrinti(ayrintilar, "Beklenen tutar", tl(sayiAl(p, "expectedAmount")));
      const gec = sayiAl(p, "daysLate");
      ayrinti(ayrintilar, "Gecikme", gec === null ? null : `${sayi(gec)} gün`);
      break;
    }
    case "consent_expiring": {
      ayrinti(ayrintilar, "İzin bitişi", gunAy(gun(p, "erisimIzniSonTrh")));
      break;
    }
    default:
      break;
  }
  return { bolumler, ayrintilar };
}

/** "Neden geldi" cümlesi: tip başına sabit (istemcinin metni; backend'in değil). */
export function nedenMetni(u: Pick<Uyari, "type" | "subtype">): string | null {
  switch (u.type) {
    case "card_due_insufficient":
      return "Kartının son ödemesi 3 gün içindeyse ve hesaplarındaki para yetmiyorsa haber veririz.";
    case "negative_forecast":
      return u.subtype === "trend"
        ? "Bu hızla harcamaya devam edersen bakiyen eksiye düşebileceği için haber veririz."
        : "Önümüzdeki 7 günde bilinen ödemelerle bakiyen eksiye düşecekse haber veririz.";
    case "kmh_in_use":
      return "Hesabın eksiye düşüp KMH kullanmaya başlayınca haber veririz; borç kapanınca uyarı kapanır.";
    case "subscription_price_increase":
      return "Düzenli ödemelerinde tutar değişince haber veririz.";
    case "salary_missing":
      return "Maaşın beklenen günde gelmeyince haber veririz; gelince uyarı kapanır.";
    case "consent_expiring":
      return "Bankanın verdiği izin en çok 6 ayda bir yenilenir; bitmesine 7 gün kala haber veririz.";
    default:
      return null;
  }
}
