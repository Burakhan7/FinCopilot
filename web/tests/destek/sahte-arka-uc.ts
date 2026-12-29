import { createHash, randomBytes, randomUUID } from "node:crypto";
import { type IncomingMessage, type ServerResponse, createServer } from "node:http";
import type { AddressInfo } from "node:net";
import { kolayPinMi, tcknGecerli, telefonuNormallestir } from "../../src/lib/kimlikKurallari";

/**
 * Sahte .NET API. Kurallar backend'deki gibi (api/src/FinCopilot.Application/Auth):
 * - refresh token döndürme ve yeniden kullanım tespiti SessionIssuer ile aynı (eski token ikinci kez gelirse oturum
 *   reuse_detected ile kapanır); süresi dolmuş access → 401, code yok (JwtBearer + UseStatusCodePages);
 * - OtpService: kod 3 dk, aynı numaraya 60 sn bekleme (otp_cooldown), saatte 5 (otp_rate_limited), bilet 10 dk ve tek
 *   kullanımlık; Register bileti kayıt kontrolünden önce doğrular ama hata durumunda kaydetmez (bilet yanmaz);
 * - Login: bilinen cihazda bilet gerekmez, yeni cihazda device_verification_required; PinGuard: 5 hatalı → 15 dk kilit
 *   (login ve unlock aynı sayaç), girişte kalan hak söylenmez (invalid_credentials), kilit açmada söylenir.
 * - Banka bağlama (W2; api/src/FinCopilot.Application/Consents, Users/SetTckn.cs): CreateConsent (tckn_required,
 *   bank_not_found, redirect_uri_not_allowed, decoupled_not_supported, consent_already_active; aynı bankadaki B/Y 01
 *   ile iptal), CompleteGkd (consent_not_pending, drm_kod_invalid; drmKod yalnız başarıda harcanır, banka hatasında
 *   502 bank_error), GetConsent (ayrık onay bankada verildiyse K), SetTckn (tckn_already_set, tckn_change_blocked,
 *   invalid_pin 403, account_locked 423, bilet, tckn_in_use). Sahte banka sayfası: /sahte-banka/gkd/{rizaNo}.
 */
export const TELEFON = "+905550000001";
export const PIN = "135790";
export const OTP = "123456";
export const AD = "Deneme Kişi";

interface Oturum {
  id: string;
  rt: string;
  onceki: string | null;
  kapali: string | null;
  cihaz: string;
  telefon: string;
}

interface Kullanici {
  pin: string;
  tckn: string | null;
  ad: string | null;
  cihazlar: Set<string>;
  hatali: number;
  kilitBitis: number;
}

interface Sinama {
  telefon: string;
  bitis: number;
  olusma: number;
  kullanildi: boolean;
  deneme: number;
}

interface Bilet {
  telefon: string;
  bitis: number;
  kullanildi: boolean;
}

const ozet = (t: string) => createHash("sha256").update(t).digest("hex");
const rastgele = (on: string) => `${on}${randomBytes(24).toString("base64url")}`;
/** Standart base64 (`+`, `/`, `=` hep bulunsun diye önek ve dolgu). */
const base64Kod = (on: string) => `${on}${randomBytes(22).toString("base64")}`;

export interface Zorla {
  durum: number;
  code?: string;
  title?: string;
  /** Kaç kez uygulansın (varsayılan: hep). */
  kez?: number;
  /** Yanıt yerine bağlantıyı kopar. */
  kopar?: boolean;
}

export type RizaDurumu = "B" | "Y" | "K" | "S" | "I";

export interface SahteRiza {
  id: string;
  telefon: string;
  hhsKod: string;
  rizaNo: string;
  gkdYontem: "A" | "Y";
  redirectUri: string;
  rizaDrm: RizaDurumu;
  rizaIptDtyKod: string | null;
  /** Tek kullanımlık; yalnız Y (başarılı callback'te null). */
  drmKod: string | null;
  createdAt: string;
  updatedAt: string;
  erisimIzniSonTrh: string | null;
  lastSync: {
    kind: "backfill" | "user_refresh" | "scheduled";
    status: "running" | "succeeded" | "failed" | "quota" | "revoked";
    startedAt: string;
    finishedAt: string | null;
  } | null;
  /** Verinin eksiksiz olduğu son an (SyncService.SyncedUntilAsync); ilk yükleme başarıyla bitince dolar. */
  syncedUntil: string | null;
  /** Bankadaki karar (ayrık onay ya da banka sayfası): yetKod ya da iptal kodu. */
  banka: { karar: "onay"; yetKod: string; bitis: number } | { karar: "ret"; kod: string } | null;
}

export interface SahteBanka {
  bankalar: { hhsKod: string; name: string; logoUrl: null; ayrik: boolean }[];
  rizalar: Map<string, SahteRiza>;
  izinliDonusler: string[];
  /** Bankanın yetKod ömrü (Mock: 5 dk). */
  yetKodOmruMs: number;
  /**
   * Banka base64 kod üretir (`+`, `/`, `=`) ve dönüş adresini kendisi yazar: sorguda `+` kodlanmadan, önde ve arada
   * tanımadığımız alanlarla (bankanın fazladan eklediği alanlar).
   */
  hamBase64Donus: boolean;
  /** /accounts, /cards, /recurring (oturumdaki kullanıcıdan bağımsız). */
  veri: { accounts: unknown[]; cards: unknown[]; recurring: unknown[] };
  /** Banka uygulamasında onay (ayrık): sonraki GET /consents/{id} bağlar. */
  bankadaOnayla(id: string): void;
  bankadaReddet(id: string, kod?: string): void;
  ilkYuklemeBitir(id: string, durum?: "succeeded" | "failed" | "quota" | "revoked"): void;
  /** Kullanıcının en yeni rızası. */
  sonRiza(telefon?: string): SahteRiza | undefined;
  /** Akışsız hazır bağlantı (Bugün testleri): varsayılan K, ilk yükleme bitmiş. */
  rizaEkle(o?: Partial<Pick<SahteRiza, "hhsKod" | "rizaDrm" | "rizaIptDtyKod" | "lastSync" | "syncedUntil" | "telefon" | "erisimIzniSonTrh" | "createdAt">>): SahteRiza;
}

/** Bugün ve Uyarılar verisi (W3): DTO'lar backend'in biçiminde, testler doldurur. */
export interface SahteBugun {
  /** Backend'in bugünü (yyyy-mm-dd, İstanbul). */
  bugun: string;
  overview: Record<string, unknown>;
  safeToSpend: Record<string, unknown>;
  /** /obligations kalemleri (ObligationDto); uç ufka göre süzer, totalKnown'u toplar. */
  yukumlulukler: Record<string, unknown>[];
  /** /forecast olayları (CashEventDto). */
  olaylar: Record<string, unknown>[];
  /** /transactions satırları (yeniden eskiye). */
  hareketler: Record<string, unknown>[];
  /** /alerts (AlertDto). */
  uyarilar: Record<string, unknown>[];
  /** POST /sync: atla → bütün bağlantılar skipped (5 dk sınırı); sonuc: kuyruğa alınanın sonucu; sure: çalışma süresi. */
  esitleme: { atla: boolean; sonuc: "succeeded" | "failed" | "quota"; sureMs: number };
  /** GET /categories (CategoryNodeDto ağacı; backend'in kataloğu). */
  kategoriler: KategoriDugumu[];
  /** GET /spending/breakdown yanıtları, anahtar `${groupBy}|${from}|${to}`; yoksa boş dağılım (önceki dönem backend kuralıyla). */
  dagilim: Map<string, Record<string, unknown>>;
  /** PUT …/category gövdeleri (sıra). */
  duzeltmeler: { kind: string; id: string; categoryId: number; applyToMerchant: boolean }[];
  /** GET /category-rules (CategoryRuleDto); DELETE silinen kuralın `reset` sayısını döndürür (alan yanıtta çıkmaz). */
  kurallar: (Record<string, unknown> & { id: string; reset?: number })[];
  /** GET /cards/cycles (CardCycleDto, backend sırasıyla). */
  kartDongu: Record<string, unknown>[];
  /** GET /cards/{id}/payment-plan (PaymentPlanDto); yoksa 404. */
  odemePlani: Map<string, Record<string, unknown>>;
  /** GET /installments/schedule (InstallmentScheduleDto). */
  taksitTakvimi: Record<string, unknown>;
  /** POST /cards/recommend: gövdeden yanıt (CardRecommendationDto); doğrulama uçta. */
  oneri: (g: { amount: number; date: string | null; installments: number | null }) => Record<string, unknown>;
  /** Öneri yanıt gecikmesi tutara göre (geç gelen yanıt testi). */
  oneriGecikmesi: (amount: number) => number;
  /** GET /forecast?days= tam yanıtı (ForecastDto, W6); null → boş tahmin + `olaylar`. */
  tahmin: ((gun: number) => Record<string, unknown>) | null;
  /** GET /kmh (KmhOverviewDto). */
  kmh: Record<string, unknown>;
  /** POST /simulate/expense: gövdeden yanıt (SimulationDto); doğrulama uçta. */
  simulasyon: (g: SimGovdesi) => Record<string, unknown>;
  /** POST /simulate/expense gövdeleri (sıra). */
  simIstekleri: SimGovdesi[];
}

export interface SimGovdesi {
  amount: number;
  type: string;
  installments: number | null;
  startDate: string | null;
  cardId: string | null;
  accountId: string | null;
}

export interface KategoriDugumu {
  id: number;
  slug: string;
  name: string;
  icon: null;
  isIncome: boolean;
  isTransfer: boolean;
  children: KategoriDugumu[];
}

/** CategoryCatalog (api/src/FinCopilot.Domain/Enrichment/CategoryCatalog.cs) sırasıyla. */
export function kategoriAgaci(): KategoriDugumu[] {
  const k = (id: number, slug: string, name: string, o: { gelir?: boolean; transfer?: boolean; alt?: KategoriDugumu[] } = {}): KategoriDugumu => ({
    id, slug, name, icon: null, isIncome: !!o.gelir, isTransfer: !!o.transfer, children: o.alt ?? [],
  });
  return [
    k(1, "market", "Market"), k(2, "yeme-icme", "Yeme-İçme"), k(3, "akaryakit", "Akaryakıt"), k(4, "ulasim", "Ulaşım"),
    k(5, "giyim", "Giyim"), k(6, "elektronik", "Elektronik"), k(7, "saglik-kozmetik", "Sağlık ve Kozmetik"), k(8, "eglence", "Eğlence"),
    k(9, "ev-yasam", "Ev ve Yaşam"), k(10, "seyahat", "Seyahat"), k(11, "abonelik", "Abonelik"),
    k(12, "fatura", "Fatura", {
      alt: [k(22, "elektrik", "Elektrik"), k(23, "dogalgaz", "Doğalgaz"), k(24, "su", "Su"), k(25, "telefon-internet", "Telefon ve İnternet")],
    }),
    k(13, "kira", "Kira"), k(14, "aidat", "Aidat"), k(15, "egitim", "Eğitim"), k(16, "vergi-sgk", "Vergi ve SGK"),
    k(17, "banka-masrafi", "Banka Masrafı"), k(33, "kredi-odemesi", "Kredi Ödemesi"),
    k(18, "kredi-karti-odemesi", "Kredi Kartı Ödemesi", { transfer: true }), k(19, "nakit-cekim", "Nakit Çekim"),
    k(20, "transfer-giden", "Giden Transfer", { transfer: true }), k(21, "diger", "Diğer"),
    k(26, "maas", "Maaş", { gelir: true }), k(27, "burs-harclik", "Burs ve Harçlık", { gelir: true }),
    k(28, "serbest-gelir", "Serbest Gelir", { gelir: true }), k(29, "transfer-gelen", "Gelen Transfer", { gelir: true, transfer: true }),
    k(30, "iade", "İade", { gelir: true }), k(31, "diger-gelir", "Diğer Gelir", { gelir: true }),
    k(32, "kendi-hesaplari-arasi", "Hesaplarım Arası", { transfer: true }),
  ];
}

/** GetSpendingBreakdownHandler.PreviousPeriod */
export function oncekiDonem(from: string, to: string): { from: string; to: string } {
  if (from.endsWith("-01") && from.slice(0, 7) === to.slice(0, 7)) {
    const [y, a] = from.split("-").map(Number);
    const pf = new Date(Date.UTC(y!, a! - 2, 1));
    const son = new Date(Date.UTC(y!, a! - 1, 0)).toISOString().slice(0, 10);
    const pt = new Date(Date.UTC(y!, a! - 2, +to.slice(8, 10))).toISOString().slice(0, 10);
    return { from: pf.toISOString().slice(0, 10), to: pt > son ? son : pt };
  }
  const gun = (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000 + 1;
  return { from: gunSonra(from, -gun), to: gunSonra(from, -1) };
}

export interface SahteArkaUc {
  adres: string;
  banka: SahteBanka;
  istekler: { yontem: string; yol: string; govde: string }[];
  oturumlar: Map<string, Oturum>;
  kullanicilar: Map<string, Kullanici>;
  /** Verilen bütün token ve bilet değerleri (sızıntı testleri). */
  sirlar: Set<string>;
  gecikme: { yenileme: number; kilitAcma: number; veri: number; me: number; giris: number; rizalar: number };
  /** Yol → gecikme (ms), ör. "/safe-to-spend" (yükleme iskeleti testleri). */
  yolGecikmesi: Map<string, number>;
  bugun: SahteBugun;
  ayar: { otpOmruMs: number; otpBeklemeMs: number; otpSaatlik: number; biletOmruMs: number };
  /** /me 401 + code döndürsün (ör. user_not_found). */
  meKodlu401: boolean;
  /** Bu yollara geçerli access token'la gelen istekte bağlantı yanıtsız kopar (zaman aşımı / ağ kopması). */
  kopar: Set<string>;
  /** Yol → zorla döndürülecek hata (kimlik denetiminden önce). */
  zorla: Map<string, Zorla>;
  kullaniciEkle(telefon: string, pin: string, ad?: string | null, cihaz?: string): void;
  erisimleriBitir(): void;
  oturumlariKapat(neden: string): void;
  sayi(yol: string): number;
  sifirla(): void;
  kapat(): Promise<void>;
}

/** RecurringTypes.All (Domain). */
const RECURRING_TIPLERI = ["subscription", "rent", "dues", "salary", "bill", "loan", "transfer_in", "transfer_out", "own_transfer", "other"];

/** RecurringItemDto (varsayılan: otomatik bulunan, aylık, önerilen abonelik). */
export function duzenliKalem(e: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    id: randomUUID(), type: "subscription", name: "Netflix", direction: "B", expectedAmount: 229.99, forecastAmount: 229.99,
    amountVariable: false, previousAmount: null, amountChangedAt: null, priceIncrease: false, periodDays: 30, dayOfMonth: null,
    nextExpectedDate: gunSonra(istGunu(), 12), lastSeenAt: null, occurrences: 6, status: "suggested", activity: "active",
    autoDetected: true, inForecast: true, merchantId: null, amountUserSet: false, nameUserSet: false, typeUserSet: false, ...e,
  };
}

/** İstanbul günü (yyyy-mm-dd) ve gün ekleme (Bugün verisi). */
export function istGunu(d = new Date()): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Istanbul", year: "numeric", month: "2-digit", day: "2-digit" }).format(d);
}
export function gunSonra(gun: string, n: number): string {
  const [y, a, g] = gun.split("-").map(Number);
  return new Date(Date.UTC(y!, a! - 1, g! + n)).toISOString().slice(0, 10);
}

/** Varsayılan Bugün verisi: (48.250 − 30.000 − 1.000) / 10 = 1.725; bugün 225 → kalan 1.500. Kalemler toplamı 30.000. */
export function bugunVarsayilan(): SahteBugun {
  const bugun = istGunu();
  const maas = gunSonra(bugun, 10);
  const yuk = (gun: number, label: string, known: number, e: Record<string, unknown> = {}) => ({
    date: gunSonra(bugun, gun), kind: "expense", type: "rent", label, known, estimated: 0, accountId: "a1", accountName: "Vadesiz",
    cardId: null, recurringItemId: randomUUID(), coverage: "covered", balance: 10_000, shortAmount: 0, kmhInterest: null, note: null, ...e,
  });
  const hareket = (gunOnce: number, title: string, amount: number, e: Record<string, unknown> = {}) => ({
    kind: "account", id: randomUUID(), accountId: "a1", cardId: null, bankCode: "9001",
    occurredAt: new Date(Date.now() - gunOnce * 86_400_000).toISOString(), amount, currency: "TRY", direction: "B",
    description: title, merchantName: title, title, category: { id: 1, slug: "market", name: "Market", icon: null, parentId: null },
    categorySource: "merchant", categoryConfidence: 0.95, categoryReason: "işyeri listesi", lowConfidence: false, mcc: null,
    isTransfer: false, spendingAmount: amount, spendingAt: new Date().toISOString(), isProvisional: false, installment: null,
    isRefund: false, refundOf: null, recurringItemId: null, ...e,
  });
  return {
    bugun,
    overview: {
      connectedBanks: 1, cash: [{ paraBirimi: "TRY", total: 48_250 }], kmhUsed: 0, cardDebt: 12_400.5, upcomingPayments: [],
      recentTransactions: [],
      dailyLimit: { dailyLimit: 1_725, spentToday: 225, remainingToday: 1_500, until: maas, deficit: 0, explanation: "" },
    },
    safeToSpend: {
      until: maas, paydaySource: "salary", days: 10, cashStartOfDay: 48_250, reserved: 30_000, safetyBuffer: 1_000,
      dailyLimit: 1_725, spentToday: 225, remainingToday: 1_500, deficit: 0,
      explanation: "Maaş günü: maaş kaleminden. Gün başı nakit 48.250,00 TL − ayrılan 30.000,00 TL − tampon 1.000,00 TL, 10 güne bölündü.",
    },
    yukumlulukler: [
      yuk(3, "Kira", 14_500),
      yuk(5, "Elektrik", 850, { type: "bill" }),
      yuk(7, "Bonus kart son ödeme", 12_400.5, { kind: "card", type: null, accountId: null, accountName: null, cardId: "k1", recurringItemId: null, coverage: "unknown_account", balance: null }),
      yuk(7, "İnternet", 449.5, { type: "bill" }),
      yuk(8, "Okul taksiti", 1_800, { type: "bill" }),
    ],
    olaylar: [{ date: maas, accountId: "a1", amount: 42_000, kind: "income", label: "Maaş", estimated: 0 }],
    hareketler: [
      hareket(0, "Migros", 225),
      hareket(0, "Shell", 1_200, { isProvisional: true, kind: "card", cardId: "k1", accountId: null }),
      hareket(1, "Teknosa", 1_000, { installment: { no: 3, count: 6, total: 6_000, label: "3/6" }, kind: "card", cardId: "k1", accountId: null }),
      hareket(1, "Yerel Esnaf", 140, { category: null, categorySource: null, categoryConfidence: null, categoryReason: null }),
      hareket(2, "Zara", 400, { isRefund: true, direction: "A", spendingAmount: -400 }),
      hareket(3, "Maaş", 42_000, { direction: "A", category: { id: 30, slug: "maas", name: "Maaş", icon: null, parentId: null }, spendingAmount: null }),
    ],
    uyarilar: [],
    esitleme: { atla: false, sonuc: "succeeded", sureMs: 300 },
    kategoriler: kategoriAgaci(),
    dagilim: new Map(),
    duzeltmeler: [],
    kurallar: [],
    kartDongu: [],
    odemePlani: new Map(),
    taksitTakvimi: { from: bugun, to: gunSonra(bugun, 90), total: 0, unexplainedCount: 0, months: [], notes: [] },
    oneri: (g) => ({
      amount: g.amount, date: g.date ?? bugun, installments: g.installments, recommended: null, alternatives: [], excluded: [],
      explanation: "Uygun kredi kartı yok: kartlar gecikmede ya da kalan limit yetmiyor.",
    }),
    oneriGecikmesi: () => 0,
    tahmin: null,
    kmh: {
      inKmh: [], pastUse: [], paidTotal: 0, paidIncludesEstimate: false, parametersApproximate: false,
      formula: "Gün sonu eksi bakiye × aylık oran / 30 × gün; üstüne faizin %15'i BSMV ve %15'i KKDF.",
    },
    simulasyon: (g) => ({
      status: "ok", type: g.type, amount: g.amount, installments: g.installments, startDate: g.startDate ?? bugun, card: null, cardReason: null,
      payments: [{ date: g.startDate ?? bugun, accountId: null, amount: -g.amount, kind: "simulated", label: "Simülasyon: tek seferlik harcama", estimated: 0 }],
      before: { lowest: 20_000, lowestDate: gunSonra(bugun, 9), firstNegative: null, dailyLimit: 1_725, deficit: 0, risks: [], knownRisks: [] },
      after: { lowest: 20_000 - g.amount, lowestDate: gunSonra(bugun, 9), firstNegative: null, dailyLimit: 1_600, deficit: 0, risks: [], knownRisks: [] },
      lowestChange: -g.amount, months: [], riskyMonths: [], notes: [], explanation: "Harcama sonrası en düşük bakiye.",
      verdict: "can", verdictReason: "none", verdictText: "Kaldırırsın: tahmin boyunca bakiyen güvenlik payının (1.000,00 TL) üstünde kalıyor.",
    }),
    simIstekleri: [],
  };
}

const VARSAYILAN_AYAR = { otpOmruMs: 3 * 60_000, otpBeklemeMs: 60_000, otpSaatlik: 5, biletOmruMs: 10 * 60_000 };

export async function sahteArkaUcBaslat(port = 0): Promise<SahteArkaUc> {
  const oturumlar = new Map<string, Oturum>(); // id → oturum
  const erisimler = new Map<string, { oturum: string; gecerli: boolean }>();
  const kullanicilar = new Map<string, Kullanici>();
  const sinamalar = new Map<string, Sinama>();
  const biletler = new Map<string, Bilet>();
  const sirlar = new Set<string>();
  const istekler: SahteArkaUc["istekler"] = [];

  const yaz = (r: ServerResponse, durum: number, govde?: unknown, icerik = "application/json; charset=utf-8") => {
    if (govde === undefined) {
      r.writeHead(durum);
      r.end();
      return;
    }
    r.writeHead(durum, { "content-type": icerik });
    r.end(typeof govde === "string" ? govde : JSON.stringify(govde));
  };
  const problem = (r: ServerResponse, durum: number, code: string, title: string) =>
    yaz(r, durum, { status: durum, title, code }, "application/problem+json; charset=utf-8");
  const dogrulama = (r: ServerResponse, alan: string, mesaj: string) =>
    yaz(
      r,
      400,
      { type: "https://tools.ietf.org/html/rfc9110#section-15.5.1", title: "One or more validation errors occurred.", status: 400, errors: { [alan]: [mesaj] } },
      "application/problem+json; charset=utf-8",
    );
  const yetkisiz = (r: ServerResponse) => yaz(r, 401, { status: 401, title: "Unauthorized" }, "application/problem+json");

  const tokenVer = (o: Oturum) => {
    const at = rastgele("eyJsahte.");
    erisimler.set(at, { oturum: o.id, gecerli: true });
    sirlar.add(at);
    sirlar.add(o.rt);
    const simdi = Date.now();
    return {
      accessToken: at,
      accessTokenExpiresAt: new Date(simdi + 15 * 60_000).toISOString(),
      refreshToken: o.rt,
      refreshTokenExpiresAt: new Date(simdi + 30 * 24 * 3600_000).toISOString(),
    };
  };

  const yeniOturum = (cihaz: string, telefon: string) => {
    for (const o of oturumlar.values()) if (o.cihaz === cihaz && !o.kapali) o.kapali = "relogin";
    const o: Oturum = { id: rastgele("s"), rt: rastgele("rt."), onceki: null, kapali: null, cihaz, telefon };
    oturumlar.set(o.id, o);
    return o;
  };

  /** SessionIssuer.ResolveAsync */
  const coz = (rt: string): Oturum | null => {
    const h = ozet(rt);
    const o = [...oturumlar.values()].find((x) => ozet(x.rt) === h);
    if (!o) {
      const eski = [...oturumlar.values()].find((x) => x.onceki === h && !x.kapali);
      if (eski) eski.kapali = "reuse_detected";
      return null;
    }
    return o.kapali ? null : o;
  };
  const dondur = (o: Oturum) => {
    o.onceki = ozet(o.rt);
    o.rt = rastgele("rt.");
    return tokenVer(o);
  };
  const bekle = (ms: number) => (ms > 0 ? new Promise((r) => setTimeout(r, ms)) : Promise.resolve());

  const kimlik = (q: IncomingMessage): Oturum | null => {
    const a = q.headers.authorization?.replace(/^Bearer /, "");
    const e = a ? erisimler.get(a) : undefined;
    if (!e || !e.gecerli) return null;
    const o = oturumlar.get(e.oturum);
    return o && !o.kapali ? o : null;
  };

  /** PinGuard.CheckAsync */
  const pinDene = (k: Kullanici, pin: string): "tamam" | "yanlis" | "kilitli" => {
    const simdi = Date.now();
    if (k.kilitBitis > simdi) return "kilitli";
    if (k.pin !== pin) {
      k.hatali++;
      if (k.hatali >= 5) {
        k.kilitBitis = simdi + 15 * 60_000;
        k.hatali = 0;
        return "kilitli";
      }
      return "yanlis";
    }
    k.hatali = 0;
    k.kilitBitis = 0;
    return "tamam";
  };
  const KILIT = "Çok fazla hatalı PIN. 15 dakika sonra tekrar deneyin ya da PIN'inizi SMS ile sıfırlayın.";

  /** RedeemTicketAsync (kaydetmeden): geçerliyse bileti döndürür, kullanılmış saymak çağıranın işi. */
  const biletBul = (deger: string | undefined, telefon: string): Bilet | null => {
    const b = deger ? biletler.get(deger) : undefined;
    return b && b.telefon === telefon && !b.kullanildi && b.bitis > Date.now() ? b : null;
  };
  const BILET_GECERSIZ = "SMS doğrulamasının süresi dolmuş. Yeni kod isteyin.";

  // --- Banka bağlama ---
  const IPTAL: Record<string, string> = {
    "01": "Yeni rıza talebi ile iptal",
    "03": "Uygulama üzerinden iptal edildi",
    "05": "Süre aşımı",
    "08": "Bankaya girilen TCKN uyuşmadı",
    "13": "Bankada vazgeçildi",
  };
  const DURUM: Record<RizaDurumu, string> = { B: "Banka onayı bekleniyor", Y: "Bankada onaylandı", K: "Bağlı", S: "Süresi doldu", I: "İptal edildi" };
  const IZINLI_DONUSLER = () => ["http://localhost:3100/gkd-donus", "http://localhost:3000/gkd-donus"];
  const bankaVarsayilan = (): SahteBanka["bankalar"] => [
    { hhsKod: "9001", name: "Anadolu Bank", logoUrl: null, ayrik: true },
    { hhsKod: "9002", name: "Ege Bank", logoUrl: null, ayrik: true },
    // Uygulamadan onayı desteklemeyen banka: BFF bağlantıyla (Y) yeniden ister.
    { hhsKod: "9003", name: "Marmara Bank", logoUrl: null, ayrik: false },
  ];
  const rizaDto = (c: SahteRiza) => ({
    id: c.id,
    hhsKod: c.hhsKod,
    bankName: banka.bankalar.find((b) => b.hhsKod === c.hhsKod)?.name ?? c.hhsKod,
    rizaDrm: c.rizaDrm,
    durum: DURUM[c.rizaDrm],
    gkdYontem: c.gkdYontem,
    rizaIptDtyKod: c.rizaIptDtyKod,
    iptalNedeni: c.rizaIptDtyKod ? (IPTAL[c.rizaIptDtyKod] ?? "Diğer") : null,
    izinTurleri: ["01", "02", "03", "04", "05", "06", "07", "08", "09"],
    erisimIzniSonTrh: c.erisimIzniSonTrh,
    createdAt: c.createdAt,
    updatedAt: c.updatedAt,
    lastSync: c.lastSync,
    syncedUntil: c.syncedUntil,
  });
  const gecis = (c: SahteRiza, drm: RizaDurumu, kod: string | null = null) => {
    c.rizaDrm = drm;
    c.rizaIptDtyKod = kod;
    c.updatedAt = new Date().toISOString();
    if (drm === "K") {
      c.erisimIzniSonTrh = new Date(Date.now() + 180 * 86_400_000).toISOString();
      c.lastSync = { kind: "backfill", status: "running", startedAt: new Date().toISOString(), finishedAt: null };
      // D23 (ConsentService.AdoptPreviousAsync): aynı bankadaki eski bağlı izin kapanır (I/01); son eşitleme bütün
      // izinlerin pencerelerinden olduğu için yeni iznin syncedUntil'i eskininki.
      for (const e of banka.rizalar.values())
        if (e !== c && e.telefon === c.telefon && e.hhsKod === c.hhsKod && e.rizaDrm === "K") {
          c.syncedUntil ??= e.syncedUntil;
          e.rizaDrm = "I";
          e.rizaIptDtyKod = "01";
          e.updatedAt = c.updatedAt;
        }
    }
  };
  /** ConsentService.SyncStatusAsync: bankadaki karar (ayrık onayda token alınır → K). */
  const bankadanTazele = (c: SahteRiza) => {
    if (c.rizaDrm !== "B" || !c.banka) return;
    if (c.banka.karar === "ret") gecis(c, "I", c.banka.kod);
    else if (c.gkdYontem === "A") gecis(c, "K");
  };
  const banka: SahteBanka = {
    bankalar: bankaVarsayilan(),
    rizalar: new Map(),
    izinliDonusler: IZINLI_DONUSLER(),
    yetKodOmruMs: 5 * 60_000,
    hamBase64Donus: false,
    veri: { accounts: [], cards: [], recurring: [] },
    bankadaOnayla(id) {
      const c = banka.rizalar.get(id)!;
      const yetKod = banka.hamBase64Donus ? base64Kod("Yk+/") : rastgele("yk-");
      c.banka = { karar: "onay", yetKod, bitis: Date.now() + banka.yetKodOmruMs };
      sirlar.add(c.banka.yetKod);
    },
    bankadaReddet(id, kod = "13") {
      banka.rizalar.get(id)!.banka = { karar: "ret", kod };
    },
    ilkYuklemeBitir(id, d = "succeeded") {
      const c = banka.rizalar.get(id)!;
      const bitis = new Date().toISOString();
      c.lastSync = { kind: "backfill", status: d, startedAt: c.lastSync?.startedAt ?? bitis, finishedAt: bitis };
      if (d === "succeeded") c.syncedUntil = bitis;
    },
    sonRiza(telefon = TELEFON) {
      return [...banka.rizalar.values()].filter((c) => c.telefon === telefon).at(-1);
    },
    rizaEkle(o = {}) {
      const simdi = new Date().toISOString();
      const c: SahteRiza = {
        id: randomUUID(),
        telefon: o.telefon ?? TELEFON,
        hhsKod: o.hhsKod ?? "9001",
        rizaNo: randomUUID(),
        gkdYontem: "Y",
        redirectUri: "http://localhost:3100/gkd-donus",
        rizaDrm: o.rizaDrm ?? "K",
        rizaIptDtyKod: o.rizaIptDtyKod !== undefined ? o.rizaIptDtyKod : o.rizaDrm === "I" ? "03" : null,
        drmKod: null,
        createdAt: o.createdAt ?? simdi,
        updatedAt: simdi,
        erisimIzniSonTrh: o.erisimIzniSonTrh !== undefined ? o.erisimIzniSonTrh : new Date(Date.now() + 180 * 86_400_000).toISOString(),
        lastSync: o.lastSync !== undefined ? o.lastSync : { kind: "backfill", status: "succeeded", startedAt: simdi, finishedAt: simdi },
        syncedUntil: o.syncedUntil !== undefined ? o.syncedUntil : simdi,
        banka: null,
      };
      banka.rizalar.set(c.id, c);
      return c;
    },
  };
  const sahipli = (o: Oturum, id: string) => {
    const c = banka.rizalar.get(id);
    return c && c.telefon === o.telefon ? c : null;
  };
  const RIZA_YOK = "Rıza bulunamadı.";
  const sahteBankaSayfasi = (c: SahteRiza, drmKod: string) => `<!doctype html><html lang="tr"><head><meta charset="utf-8"><title>Sahte banka</title></head>
<body><h1>${banka.bankalar.find((b) => b.hhsKod === c.hhsKod)?.name} – izin onayı</h1>
<form method="post" action="/sahte-banka/gkd/${c.rizaNo}"><input type="hidden" name="drmKod" value="${drmKod}">
<button name="karar" value="onay">Onayla</button><button name="karar" value="ret">Vazgeç</button><button name="karar" value="tckn">Kimlik uyuşmadı</button></form></body></html>`;

  const durum: SahteArkaUc = {
    adres: "",
    banka,
    istekler,
    oturumlar,
    kullanicilar,
    sirlar,
    gecikme: { yenileme: 0, kilitAcma: 0, veri: 0, me: 0, giris: 0, rizalar: 0 },
    yolGecikmesi: new Map(),
    bugun: bugunVarsayilan(),
    ayar: { ...VARSAYILAN_AYAR },
    meKodlu401: false,
    kopar: new Set(),
    zorla: new Map(),
    kullaniciEkle(telefon, pin, ad = AD, cihaz) {
      kullanicilar.set(telefon, { pin, tckn: null, ad, cihazlar: new Set(cihaz ? [cihaz] : []), hatali: 0, kilitBitis: 0 });
    },
    erisimleriBitir() {
      for (const e of erisimler.values()) e.gecerli = false;
    },
    oturumlariKapat(neden) {
      for (const o of oturumlar.values()) o.kapali ??= neden;
    },
    sayi(yol) {
      return istekler.filter((i) => i.yol.split("?")[0] === yol).length;
    },
    sifirla() {
      istekler.length = 0;
      oturumlar.clear();
      erisimler.clear();
      kullanicilar.clear();
      sinamalar.clear();
      biletler.clear();
      durum.kullaniciEkle(TELEFON, PIN);
      durum.gecikme = { yenileme: 0, kilitAcma: 0, veri: 0, me: 0, giris: 0, rizalar: 0 };
      durum.ayar = { ...VARSAYILAN_AYAR };
      durum.meKodlu401 = false;
      durum.kopar.clear();
      durum.zorla.clear();
      banka.bankalar = bankaVarsayilan();
      banka.rizalar.clear();
      banka.izinliDonusler = IZINLI_DONUSLER();
      banka.yetKodOmruMs = 5 * 60_000;
      banka.hamBase64Donus = false;
      banka.veri = { accounts: [], cards: [], recurring: [] };
      durum.yolGecikmesi.clear();
      durum.bugun = bugunVarsayilan();
    },
    kapat: () => new Promise((r) => sunucu.close(() => r())),
  };
  durum.kullaniciEkle(TELEFON, PIN);

  const sunucu = createServer(async (q, r) => {
    let ham = "";
    for await (const p of q) ham += p;
    const yol = q.url ?? "/";
    const salt = yol.split("?")[0]!;
    istekler.push({ yontem: q.method ?? "GET", yol, govde: ham });
    const form = (q.headers["content-type"] ?? "").startsWith("application/x-www-form-urlencoded");
    const g = (form ? Object.fromEntries(new URLSearchParams(ham)) : ham ? JSON.parse(ham) : {}) as Record<string, string>;
    const anahtar = `${q.method} ${salt}`;
    if (durum.kopar.has(salt) && kimlik(q)) {
      q.socket.destroy();
      return;
    }
    const z = durum.zorla.get(salt);
    if (z && (z.kez === undefined || z.kez > 0)) {
      if (z.kez !== undefined && --z.kez === 0) durum.zorla.delete(salt);
      if (z.kopar) {
        q.socket.destroy();
        return;
      }
      return z.code ? problem(r, z.durum, z.code, z.title ?? z.code) : yaz(r, z.durum, { status: z.durum, title: z.title ?? "Hata" }, "application/problem+json");
    }
    const telefon = telefonuNormallestir(g.phone);

    switch (anahtar) {
      case "GET /health":
        return yaz(r, 200, "Healthy", "text/plain");
      case "POST /auth/otp": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        const simdi = Date.now();
        const son = [...sinamalar.values()].filter((s) => s.telefon === telefon && s.olusma > simdi - 3600_000);
        if (son.some((s) => s.olusma > simdi - durum.ayar.otpBeklemeMs))
          return problem(r, 429, "otp_cooldown", "Yeni kod istemeden önce biraz bekleyin.");
        if (son.length >= durum.ayar.otpSaatlik) return problem(r, 429, "otp_rate_limited", "Çok fazla kod istendi. Daha sonra tekrar deneyin.");
        const id = randomUUID();
        sinamalar.set(id, { telefon, olusma: simdi, bitis: simdi + durum.ayar.otpOmruMs, kullanildi: false, deneme: 0 });
        return yaz(r, 200, { challengeId: id, expiresAt: new Date(simdi + durum.ayar.otpOmruMs).toISOString() });
      }
      case "POST /auth/otp/verify": {
        if (!/^\d{6}$/.test(g.code ?? "")) return dogrulama(r, "Code", "Doğrulama kodu 6 haneli olmalı.");
        const s = sinamalar.get(g.challengeId ?? "");
        const gecersiz = () => problem(r, 400, "otp_invalid", "Doğrulama kodu hatalı veya süresi dolmuş.");
        if (!s || s.telefon !== telefon || s.kullanildi || s.bitis <= Date.now() || s.deneme >= 5) return gecersiz();
        if (g.code !== OTP) {
          s.deneme++;
          return gecersiz();
        }
        s.kullanildi = true;
        const bilet = randomBytes(32).toString("base64url");
        const bitis = Date.now() + durum.ayar.biletOmruMs;
        biletler.set(bilet, { telefon: s.telefon, bitis, kullanildi: false });
        sirlar.add(bilet);
        return yaz(r, 200, { verificationToken: bilet, expiresAt: new Date(bitis).toISOString(), registered: kullanicilar.has(s.telefon) });
      }
      case "POST /auth/register": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (!g.verificationToken) return dogrulama(r, "VerificationToken", "SMS doğrulaması gerekli.");
        if (g.platform !== "web" || !g.deviceId) return dogrulama(r, "DeviceId", "Cihaz bilgisi eksik.");
        if (g.fullName && g.fullName.trim().length < 2) return dogrulama(r, "FullName", "'Full Name' en az 2 karakter olmalı.");
        if (!/^\d{6}$/.test(g.pin ?? "")) return dogrulama(r, "Pin", "PIN 6 haneli rakam olmalı.");
        if (kolayPinMi(g.pin!)) return dogrulama(r, "Pin", "PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).");
        const b = biletBul(g.verificationToken, telefon);
        if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
        if (kullanicilar.has(telefon)) return problem(r, 409, "phone_already_registered", "Bu telefon numarası zaten kayıtlı. Giriş yapın.");
        b.kullanildi = true;
        durum.kullaniciEkle(telefon, g.pin!, g.fullName?.trim() || null, g.deviceId);
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId, telefon)));
      }
      case "POST /auth/login": {
        await bekle(durum.gecikme.giris);
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (g.platform !== "web" || !g.deviceId) return dogrulama(r, "DeviceId", "Cihaz bilgisi eksik.");
        const k = kullanicilar.get(telefon);
        const yanlis = () => problem(r, 401, "invalid_credentials", "Telefon numarası veya PIN hatalı.");
        if (!k) return yanlis();
        const p = pinDene(k, g.pin ?? "");
        if (p === "kilitli") return problem(r, 423, "account_locked", KILIT);
        if (p === "yanlis") return yanlis();
        if (!k.cihazlar.has(g.deviceId)) {
          if (!g.verificationToken) return problem(r, 403, "device_verification_required", "Yeni cihaz: SMS ile doğrulama gerekli.");
          const b = biletBul(g.verificationToken, telefon);
          if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
          b.kullanildi = true;
          k.cihazlar.add(g.deviceId);
        }
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId, telefon)));
      }
      case "POST /auth/pin/reset": {
        if (!telefon) return dogrulama(r, "Phone", "Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
        if (!g.verificationToken) return dogrulama(r, "VerificationToken", "'Verification Token' boş olmamalı.");
        if (!/^\d{6}$/.test(g.newPin ?? "")) return dogrulama(r, "NewPin", "PIN 6 haneli rakam olmalı.");
        if (kolayPinMi(g.newPin!)) return dogrulama(r, "NewPin", "PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).");
        const b = biletBul(g.verificationToken, telefon);
        if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
        const k = kullanicilar.get(telefon);
        if (!k) return problem(r, 404, "user_not_found", "Bu numarayla kayıtlı hesap yok.");
        b.kullanildi = true;
        k.pin = g.newPin!;
        k.hatali = 0;
        k.kilitBitis = 0;
        for (const o of oturumlar.values()) if (o.telefon === telefon) o.kapali ??= "pin_reset";
        k.cihazlar.add(g.deviceId ?? "");
        return yaz(r, 200, tokenVer(yeniOturum(g.deviceId ?? "", telefon)));
      }
      case "POST /auth/refresh": {
        await bekle(durum.gecikme.yenileme);
        const o = coz(g.refreshToken ?? "");
        if (!o) return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        return yaz(r, 200, dondur(o));
      }
      case "POST /auth/unlock": {
        await bekle(durum.gecikme.kilitAcma);
        const o = coz(g.refreshToken ?? "");
        if (!o) return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        if (o.cihaz !== g.deviceId) {
          o.kapali = "device_mismatch";
          return problem(r, 401, "invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");
        }
        const k = kullanicilar.get(o.telefon);
        if (k) {
          const p = pinDene(k, g.pin ?? "");
          if (p === "kilitli") return problem(r, 423, "account_locked", KILIT);
          if (p === "yanlis") return problem(r, 401, "invalid_pin", `PIN hatalı. ${5 - k.hatali} deneme hakkın kaldı.`);
        }
        return yaz(r, 200, dondur(o));
      }
      case "POST /auth/logout": {
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        o.kapali = "logout";
        return yaz(r, 204);
      }
      case "GET /me": {
        // Gerçek API gibi: kimlik isteğin başında doğrulanır, iş sonra (gecikme işin süresi).
        if (durum.meKodlu401) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        await bekle(durum.gecikme.veri + durum.gecikme.me);
        const k = kullanicilar.get(o.telefon);
        if (!k) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        return yaz(r, 200, {
          id: randomUUID(),
          phone: o.telefon,
          fullName: k.ad,
          hasTckn: k.tckn !== null,
          tcknMasked: k.tckn ? `${k.tckn.slice(0, 3)}*****${k.tckn.slice(8)}` : null,
          createdAt: new Date().toISOString(),
        });
      }
      case "PUT /me/tckn": {
        // SetTcknHandler
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        const k = kullanicilar.get(o.telefon);
        if (!k) return problem(r, 401, "user_not_found", "Kullanıcı bulunamadı.");
        if (!tcknGecerli(g.tckn ?? "")) return dogrulama(r, "Tckn", "Geçerli bir T.C. kimlik numarası girin.");
        const benim = [...banka.rizalar.values()].filter((c) => c.telefon === o.telefon);
        let bekleyenler: SahteRiza[] = [];
        if (k.tckn !== null) {
          if (g.pin === undefined || g.verificationToken === undefined)
            return problem(r, 409, "tckn_already_set", "Kimlik numarası daha önce kaydedildi. Değiştirmek için SMS kodu ve PIN gerekir.");
          if (benim.some((c) => c.rizaDrm === "K"))
            return problem(r, 409, "tckn_change_blocked", "Bağlı bankan varken kimlik numarası değiştirilemez. Önce bağlantıları kaldır.");
          bekleyenler = benim.filter((c) => c.rizaDrm === "B" || c.rizaDrm === "Y");
          const p = pinDene(k, g.pin);
          if (p === "kilitli") return problem(r, 423, "account_locked", KILIT);
          if (p === "yanlis") return problem(r, 403, "invalid_pin", `PIN hatalı. ${5 - k.hatali} deneme hakkın kaldı.`);
          const b = biletBul(g.verificationToken, o.telefon);
          if (!b) return problem(r, 400, "verification_invalid", BILET_GECERSIZ);
          b.kullanildi = true;
          if (k.tckn === g.tckn) return yaz(r, 204);
        }
        if ([...kullanicilar.entries()].some(([t, x]) => t !== o.telefon && x.tckn === g.tckn))
          return problem(r, 409, "tckn_in_use", "Bu kimlik numarası başka bir hesapta kayıtlı.");
        k.tckn = g.tckn!;
        for (const c of bekleyenler) gecis(c, "I", "03");
        return yaz(r, 204);
      }
      case "GET /banks": {
        if (!kimlik(q)) return yetkisiz(r);
        return yaz(r, 200, banka.bankalar.map(({ hhsKod, name, logoUrl }) => ({ hhsKod, name, logoUrl })));
      }
      case "GET /consents": {
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        await bekle(durum.gecikme.rizalar);
        return yaz(r, 200, [...banka.rizalar.values()].filter((c) => c.telefon === o.telefon).map(rizaDto));
      }
      case "POST /consents": {
        // CreateConsentHandler
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        const k = kullanicilar.get(o.telefon)!;
        if (!k.tckn) return problem(r, 409, "tckn_required", "Banka bağlamak için önce kimlik numaranızı girin.");
        const b = banka.bankalar.find((x) => x.hhsKod === g.hhsKod);
        if (!b) return problem(r, 404, "bank_not_found", "Banka bulunamadı.");
        if (g.redirectUri && !banka.izinliDonusler.includes(g.redirectUri))
          return problem(r, 400, "redirect_uri_not_allowed", "Bu dönüş adresine izin verilmiyor.");
        const yontem = g.gkdYontem === "A" ? "A" : "Y";
        if (yontem === "A" && !b.ayrik) return problem(r, 400, "decoupled_not_supported", "Bu banka uygulamasından onay (ayrık GKD) desteklemiyor.");
        // D23: renew ile bağlı (K) izin dururken yenisi istenebilir; bekleyenler (B/Y) her zaman kapanır.
        const ayni = [...banka.rizalar.values()].filter((c) => c.telefon === o.telefon && c.hhsKod === b.hhsKod);
        if ((g.renew as unknown) !== true && ayni.some((c) => c.rizaDrm === "K")) return problem(r, 409, "consent_already_active", "Bu banka zaten bağlı.");
        for (const c of ayni) if (c.rizaDrm === "B" || c.rizaDrm === "Y") gecis(c, "I", "01");
        const simdi = new Date().toISOString();
        const c: SahteRiza = {
          id: randomUUID(),
          telefon: o.telefon,
          hhsKod: b.hhsKod,
          rizaNo: randomUUID(),
          gkdYontem: yontem,
          redirectUri: g.redirectUri ?? "fincopilot://gkd-donus",
          rizaDrm: "B",
          rizaIptDtyKod: null,
          drmKod: yontem === "Y" ? (banka.hamBase64Donus ? base64Kod("Dr+/") : randomBytes(24).toString("base64url")) : null,
          createdAt: simdi,
          updatedAt: simdi,
          erisimIzniSonTrh: null,
          lastSync: null,
          syncedUntil: null,
          banka: null,
        };
        if (c.drmKod) sirlar.add(c.drmKod);
        banka.rizalar.set(c.id, c);
        return yaz(r, 201, {
          consentId: c.id,
          gkdYontem: yontem,
          gkdUrl: yontem === "Y" ? `${durum.adres}/sahte-banka/gkd/${c.rizaNo}?drmKod=${encodeURIComponent(c.drmKod!)}` : null,
        });
      }
      case "GET /accounts":
      case "GET /cards": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.gecikme.veri);
        return yaz(r, 200, banka.veri[salt.slice(1) as "accounts" | "cards"]);
      }
      case "GET /recurring": {
        // ListRecurringQuery: reddedilenler ve bitmişler yalnız istenirse.
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.gecikme.veri);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        const sorgu = new URL(yol, "http://x").searchParams;
        const liste = (banka.veri.recurring as Record<string, unknown>[]).filter(
          (x) => (sorgu.get("includeRejected") === "true" || x.status !== "rejected") && (sorgu.get("includeInactive") === "true" || x.activity !== "inactive"),
        );
        return yaz(r, 200, liste);
      }
      case "POST /recurring": {
        // CreateRecurringValidator + handler: manual, kullanıcı alanları, yön tipten.
        if (!kimlik(q)) return yetkisiz(r);
        const gv = g as unknown as { name?: string; type?: string; amount?: number; periodDays?: number; nextExpectedDate?: string; direction?: string | null };
        if (!gv.name?.trim() || gv.name.length > 128) return dogrulama(r, "Name", "'Name' boş olamaz.");
        if (!RECURRING_TIPLERI.includes(gv.type ?? "")) return dogrulama(r, "Type", "Bilinmeyen düzenli kalem tipi.");
        if (!(Number(gv.amount) > 0)) return dogrulama(r, "Amount", "'Amount' 0'dan büyük olmalı.");
        if (![7, 14, 30, 90, 365].includes(Number(gv.periodDays))) return dogrulama(r, "PeriodDays", "Periyot 7, 14, 30, 90 ya da 365 gün olmalı.");
        if (gv.direction != null && gv.direction !== "A" && gv.direction !== "B") return dogrulama(r, "Direction", "direction A ya da B olmalı.");
        const kalem = duzenliKalem({
          name: gv.name.trim(), type: gv.type, expectedAmount: gv.amount, forecastAmount: gv.amount, periodDays: gv.periodDays,
          nextExpectedDate: gv.nextExpectedDate, status: "manual", source: "manual", autoDetected: false,
          direction: gv.direction ?? (gv.type === "salary" || gv.type === "transfer_in" ? "A" : "B"),
          amountUserSet: true, nameUserSet: true, typeUserSet: true,
        });
        banka.veri.recurring.push(kalem);
        return yaz(r, 201, kalem);
      }
      case "GET /overview":
      case "GET /safe-to-spend":
      case "GET /obligations":
      case "GET /forecast":
      case "GET /transactions":
      case "GET /alerts":
      case "POST /sync": {
        const o = kimlik(q);
        if (!o) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        const b = durum.bugun;
        const sorgu = new URL(yol, "http://x").searchParams;
        if (salt === "/overview") return yaz(r, 200, b.overview);
        if (salt === "/safe-to-spend") return yaz(r, 200, b.safeToSpend);
        if (salt === "/obligations") {
          // GetObligationsValidator: 0–90; kalemler bugün..bugün+days (dahil), toplam backend'de.
          const gun = Number(sorgu.get("days") ?? 30);
          if (!Number.isInteger(gun) || gun < 0 || gun > 90) return dogrulama(r, "Days", "'Days' 0 ile 90 arasında olmalı.");
          const to = gunSonra(b.bugun, gun);
          const items = b.yukumlulukler.filter((i) => String(i.date) >= b.bugun && String(i.date) <= to);
          const toplam = items.reduce((t, i) => t + Number(i.known), 0);
          return yaz(r, 200, {
            from: b.bugun, to, totalKnown: Math.round(toplam * 100) / 100, totalEstimated: 0, peakDay: items[0]?.date ?? null,
            peakAmount: 0, totalLowest: 0, totalLowestDate: b.bugun, items,
          });
        }
        if (salt === "/forecast") {
          const gun = Number(sorgu.get("days") ?? 30);
          if (![30, 60, 90].includes(gun)) return dogrulama(r, "Days", "'Days' 30, 60 ya da 90 olmalı.");
          if (b.tahmin) return yaz(r, 200, b.tahmin(gun));
          const to = gunSonra(b.bugun, gun);
          return yaz(r, 200, {
            from: b.bugun, to, startBalance: 0, accounts: [], days: [], lowest: 0, lowestDate: b.bugun, firstNegative: null,
            risks: [], transfers: [], notes: [], explanation: "", knownRisks: [],
            events: b.olaylar.filter((e) => String(e.date) >= b.bugun && String(e.date) <= to),
          });
        }
        if (salt === "/transactions") {
          // ListTransactionsHandler: from/to İstanbul günü (dahil), kategori altlarıyla, q işyeri/karşı taraf/açıklamada.
          // Opak imleç burada "c" + sıra numarası; bozuksa 400 invalid_cursor.
          const limit = Math.min(200, Number(sorgu.get("limit") ?? 50));
          const from = sorgu.get("from");
          const to = sorgu.get("to");
          const kat = sorgu.get("category");
          const kapsam = kat ? kategoriKapsami(b.kategoriler, Number(kat)) : null;
          const q = sorgu.get("q")?.trim().toLocaleUpperCase("tr-TR");
          if (q && q.length > 100) return dogrulama(r, "Q", "'Q' en fazla 100 karakter olmalı.");
          if (sorgu.get("accountId") && sorgu.get("cardId")) return dogrulama(r, "", "accountId ve cardId birlikte verilemez.");
          const satirlar = b.hareketler.filter((h) => {
            const g = istGunu(new Date(String(h.occurredAt)));
            const c = h.category as { id: number } | null;
            if (from && g < from) return false;
            if (to && g > to) return false;
            if (kapsam && (!c || !kapsam.has(c.id))) return false;
            if (sorgu.get("uncategorized") === "true" && c) return false;
            if (sorgu.get("lowConfidence") === "true" && !h.lowConfidence) return false;
            if (sorgu.get("accountId") && h.accountId !== sorgu.get("accountId")) return false;
            if (sorgu.get("cardId") && h.cardId !== sorgu.get("cardId")) return false;
            if (q && ![h.merchantName, h.title, h.description].some((x) => String(x ?? "").toLocaleUpperCase("tr-TR").includes(q))) return false;
            return true;
          });
          const imlec = sorgu.get("cursor");
          if (imlec !== null && !/^c\d+$/.test(imlec)) return problem(r, 400, "invalid_cursor", "Geçersiz sayfa imleci.");
          const bas = imlec ? Number(imlec.slice(1)) : 0;
          const items = satirlar.slice(bas, bas + limit);
          return yaz(r, 200, { items, nextCursor: bas + limit < satirlar.length ? `c${bas + limit}` : null });
        }
        if (salt === "/alerts") {
          const acik = b.uyarilar.filter((u) => !u.resolvedAt);
          if (sorgu.get("unread") === "true") return yaz(r, 200, acik.filter((u) => !u.readAt));
          return yaz(r, 200, sorgu.get("include") === "resolved" ? b.uyarilar : acik);
        }
        // POST /sync (RequestRefresh): onaylı bağlantılar; 5 dk sınırı "atla" ile.
        const k = [...banka.rizalar.values()].filter((c) => c.telefon === o.telefon && c.rizaDrm === "K");
        if (b.esitleme.atla) return yaz(r, 202, { queued: [], skipped: k.map((c) => c.id) });
        const basla = new Date().toISOString();
        for (const c of k) {
          c.lastSync = { kind: "user_refresh", status: "running", startedAt: basla, finishedAt: null };
          setTimeout(() => {
            const bitis = new Date().toISOString();
            c.lastSync = { kind: "user_refresh", status: b.esitleme.sonuc, startedAt: basla, finishedAt: bitis };
            if (b.esitleme.sonuc === "succeeded") c.syncedUntil = bitis;
          }, b.esitleme.sureMs);
        }
        return yaz(r, 202, { queued: k.map((c) => c.id), skipped: [] });
      }
      case "GET /kmh": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        return yaz(r, 200, durum.bugun.kmh);
      }
      case "POST /simulate/expense": {
        if (!kimlik(q)) return yetkisiz(r);
        // SimulateExpenseValidator + handler: 0 < tutar ≤ 100.000.000, tür, taksit 1–36 yalnız taksitte, tarih bugün..bugün+365.
        const gv = g as unknown as SimGovdesi;
        const b = durum.bugun;
        b.simIstekleri.push(gv);
        if (!(gv.amount > 0) || gv.amount > 100_000_000) return dogrulama(r, "Amount", "'Amount' 0 ile 100.000.000 arasında olmalı.");
        if (!["one_off", "monthly", "installment"].includes(gv.type)) return dogrulama(r, "Type", "type one_off, monthly ya da installment olmalı.");
        if (gv.type === "installment" && (gv.installments == null || gv.installments < 1 || gv.installments > 36))
          return dogrulama(r, "Installments", "'Installments' 1 ile 36 arasında olmalı.");
        if (gv.type !== "installment" && gv.installments != null) return dogrulama(r, "Installments", "installments yalnız taksitte.");
        if (gv.startDate && (gv.startDate < b.bugun || gv.startDate > gunSonra(b.bugun, 365)))
          return problem(r, 400, "invalid_date", "Başlangıç tarihi bugün ile bir yıl sonrası arasında olmalı.");
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        return yaz(r, 200, b.simulasyon(gv));
      }
      case "GET /cards/cycles": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        return yaz(r, 200, durum.bugun.kartDongu);
      }
      case "POST /cards/recommend": {
        if (!kimlik(q)) return yetkisiz(r);
        // RecommendCardValidator + handler: 0 < tutar ≤ 100.000.000, taksit 1–36, tarih bugün..bugün+365.
        const gv = g as unknown as { amount: number; date?: string | null; installments?: number | null };
        if (!(gv.amount > 0) || gv.amount > 100_000_000) return dogrulama(r, "Amount", "'Amount' 0 ile 100.000.000 arasında olmalı.");
        if (gv.installments != null && (gv.installments < 1 || gv.installments > 36)) return dogrulama(r, "Installments", "'Installments' 1 ile 36 arasında olmalı.");
        const b = durum.bugun;
        if (gv.date && (gv.date < b.bugun || gv.date > gunSonra(b.bugun, 365)))
          return problem(r, 400, "invalid_date", "Harcama tarihi bugün ile bir yıl sonrası arasında olmalı.");
        await bekle(b.oneriGecikmesi(gv.amount));
        return yaz(r, 200, b.oneri({ amount: gv.amount, date: gv.date ?? null, installments: gv.installments ?? null }));
      }
      case "GET /category-rules": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        return yaz(r, 200, durum.bugun.kurallar.map((k) => Object.fromEntries(Object.entries(k).filter(([ad]) => ad !== "reset"))));
      }
      case "GET /installments/schedule": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        return yaz(r, 200, durum.bugun.taksitTakvimi);
      }
      case "GET /categories": {
        if (!kimlik(q)) return yetkisiz(r);
        return yaz(r, 200, durum.bugun.kategoriler);
      }
      case "GET /spending/breakdown": {
        if (!kimlik(q)) return yetkisiz(r);
        await bekle(durum.yolGecikmesi.get(salt) ?? 0);
        const sorgu = new URL(yol, "http://x").searchParams;
        const grup = sorgu.get("groupBy") ?? "category";
        if (!["category", "merchant", "bank"].includes(grup)) return dogrulama(r, "GroupBy", "groupBy category, merchant ya da bank olmalı.");
        const to = sorgu.get("to") ?? durum.bugun.bugun;
        const from = sorgu.get("from") ?? `${to.slice(0, 7)}-01`;
        if ((Date.parse(to) - Date.parse(from)) / 86_400_000 > 366) return dogrulama(r, "", "Aralık en fazla 1 yıl olabilir.");
        const hazir = durum.bugun.dagilim.get(`${grup}|${from}|${to}`);
        return yaz(r, 200, {
          from, to, groupBy: grup, currency: "TRY", total: 0, pendingTotal: 0, refundTotal: 0,
          previous: { ...oncekiDonem(from, to), total: 0 }, changePercent: null, groups: [], otherCurrencies: [], ...hazir,
        });
      }
      default: {
        const tek = /^\/transactions\/(account|card)\/([0-9a-f-]{36})(\/category)?$/.exec(salt);
        if (tek) {
          if (!kimlik(q)) return yetkisiz(r);
          await bekle(durum.yolGecikmesi.get(tek[3] ? "/category" : "/transactions/tek") ?? 0);
          const h = durum.bugun.hareketler.find((x) => x.kind === tek[1] && x.id === tek[2]);
          if (q.method === "GET" && !tek[3]) return h ? yaz(r, 200, h) : problem(r, 404, "transaction_not_found", "İşlem bulunamadı.");
          if (q.method === "PUT" && tek[3]) {
            // CorrectCategoryHandler: hedef "user"; hepsine uygula → aynı işyeri adı taşıyan diğer satırlar (kullanıcınınkiler hariç).
            const gv = g as unknown as { categoryId: number; applyToMerchant?: boolean };
            if (!h) return problem(r, 404, "transaction_not_found", "İşlem bulunamadı.");
            const kat = kategoriBul(durum.bugun.kategoriler, gv.categoryId);
            if (!kat) return dogrulama(r, "CategoryId", "Bilinmeyen kategori.");
            const yap = (x: Record<string, unknown>) =>
              Object.assign(x, { category: kat, categorySource: "user", categoryEvidence: null, lowConfidence: false, categoryReason: "kullanıcı düzeltmesi" });
            let updated = 0;
            if (gv.applyToMerchant) {
              if (!h.merchantName) return problem(r, 400, "no_rule_key", "Bu işlem için işyeri ya da açıklama anahtarı yok.");
              for (const x of durum.bugun.hareketler)
                if (x !== h && x.merchantName === h.merchantName && x.direction === h.direction && x.categorySource !== "user") {
                  yap(x);
                  updated++;
                }
            }
            yap(h);
            durum.bugun.duzeltmeler.push({ kind: tek[1]!, id: tek[2]!, categoryId: gv.categoryId, applyToMerchant: !!gv.applyToMerchant });
            return yaz(r, 200, { updated, ruleId: gv.applyToMerchant ? randomUUID() : null });
          }
        }
        const duz = /^\/recurring\/([0-9a-z-]+)$/.exec(salt);
        if (duz && (q.method === "PUT" || q.method === "DELETE")) {
          // UpdateRecurringHandler / DeleteRecurringHandler.
          if (!kimlik(q)) return yetkisiz(r);
          await bekle(durum.yolGecikmesi.get("/recurring/yaz") ?? 0);
          const liste = banka.veri.recurring as Record<string, unknown>[];
          const k = liste.find((x) => x.id === duz[1]);
          if (!k) return problem(r, 404, "recurring_not_found", "Düzenli kalem bulunamadı.");
          if (q.method === "DELETE") {
            if (k.status !== "manual") return problem(r, 409, "not_manual", "Yalnız elle eklenen kalem silinir; tespit edilen kalemi reddedin.");
            liste.splice(liste.indexOf(k), 1);
            return yaz(r, 204);
          }
          const gv = g as unknown as { action?: string | null; expectedAmount?: number | null; name?: string | null; type?: string | null };
          if (gv.action != null && !["confirm", "reject", "restore"].includes(gv.action)) return dogrulama(r, "Action", "action confirm, reject ya da restore olmalı.");
          if (gv.expectedAmount != null && !(gv.expectedAmount > 0)) return dogrulama(r, "ExpectedAmount", "'Expected Amount' 0'dan büyük olmalı.");
          if (gv.name != null && (!gv.name.trim() || gv.name.length > 128)) return dogrulama(r, "Name", "'Name' boş olamaz.");
          if (gv.type != null && !RECURRING_TIPLERI.includes(gv.type)) return dogrulama(r, "Type", "Bilinmeyen düzenli kalem tipi.");
          if (gv.action == null && gv.expectedAmount == null && gv.name == null && gv.type == null) return dogrulama(r, "", "Değişecek bir alan yok.");
          if (gv.action != null && k.status === "manual") return problem(r, 400, "manual_item", "Elle eklenen kalem onaylanmaz ya da reddedilmez; silinebilir.");
          if (gv.action === "restore" && k.status !== "rejected") return problem(r, 409, "not_rejected", "Yalnız reddedilen kalem geri alınır.");
          if (gv.action) k.status = { confirm: "confirmed", reject: "rejected", restore: "suggested" }[gv.action];
          if (gv.expectedAmount != null)
            Object.assign(k, { expectedAmount: gv.expectedAmount, forecastAmount: gv.expectedAmount, amountVariable: false, priceIncrease: false, amountUserSet: true });
          if (gv.name != null) Object.assign(k, { name: gv.name.trim(), nameUserSet: true });
          if (gv.type != null) Object.assign(k, { type: gv.type, typeUserSet: true });
          return yaz(r, 200, k);
        }
        const plan = /^\/cards\/([0-9a-z-]+)\/payment-plan$/.exec(salt);
        if (plan && q.method === "GET") {
          if (!kimlik(q)) return yetkisiz(r);
          await bekle(durum.yolGecikmesi.get("/payment-plan") ?? 0);
          const p = durum.bugun.odemePlani.get(plan[1]!);
          // Controller: kart kullanıcının değilse gövdesiz 404 (NotFound()).
          return p ? yaz(r, 200, p) : yaz(r, 404, { status: 404, title: "Not Found" }, "application/problem+json");
        }
        const kural = /^\/category-rules\/([0-9a-z-]+)$/.exec(salt);
        if (kural && q.method === "DELETE") {
          // DeleteCategoryRuleHandler: kuralın değiştirdiği satırlar yeniden kategorize edilir, sayı `reset`.
          if (!kimlik(q)) return yetkisiz(r);
          await bekle(durum.yolGecikmesi.get("/category-rules/sil") ?? 0);
          const i = durum.bugun.kurallar.findIndex((x) => x.id === kural[1]);
          if (i < 0) return problem(r, 404, "rule_not_found", "Kural bulunamadı.");
          const [k] = durum.bugun.kurallar.splice(i, 1);
          return yaz(r, 200, { reset: k!.reset ?? 0 });
        }
        const okundu = /^\/alerts\/([0-9a-z-]+)\/read$/.exec(salt);
        if (okundu && q.method === "PUT") {
          if (!kimlik(q)) return yetkisiz(r);
          await bekle(durum.yolGecikmesi.get("/alerts/read") ?? 0);
          const u = durum.bugun.uyarilar.find((x) => x.id === okundu[1]);
          if (!u) return problem(r, 404, "alert_not_found", "Uyarı bulunamadı.");
          u.readAt ??= new Date().toISOString();
          return yaz(r, 204);
        }
        const m = /^\/consents\/([0-9a-f-]{36})(\/callback)?$/.exec(salt);
        if (m) {
          const o = kimlik(q);
          if (!o) return yetkisiz(r);
          const c = sahipli(o, m[1]!);
          if (!c) return problem(r, 404, "consent_not_found", RIZA_YOK);
          if (q.method === "GET" && !m[2]) {
            // GetConsentHandler: durum bankadan tazelenir.
            bankadanTazele(c);
            return yaz(r, 200, rizaDto(c));
          }
          if (q.method === "DELETE" && !m[2]) {
            if (c.rizaDrm === "B" || c.rizaDrm === "Y" || c.rizaDrm === "K") gecis(c, "I", "03");
            return yaz(r, 204);
          }
          if (q.method === "POST" && m[2]) {
            // CompleteGkdHandler (gecikme: iki sekmenin aynı anda gelmesi)
            await bekle(durum.gecikme.veri);
            if (c.rizaDrm !== "B" || !c.drmKod) return problem(r, 409, "consent_not_pending", "Bu bağlantı isteği artık beklemede değil.");
            if (c.rizaNo !== g.rizaNo || c.drmKod !== g.drmKod) return problem(r, 400, "drm_kod_invalid", "Banka dönüşü doğrulanamadı.");
            if (!g.yetKod) {
              c.drmKod = null;
              bankadanTazele(c);
              return yaz(r, 200, rizaDto(c));
            }
            const bk = c.banka;
            if (!bk || bk.karar !== "onay" || bk.yetKod !== g.yetKod || bk.bitis <= Date.now())
              // HHS reddetti: HhsExceptionHandler → 502; drmKod harcanmaz (SaveChanges yok).
              return yaz(
                r,
                502,
                { status: 502, title: "Banka isteği reddetti.", code: "bank_error", bankErrorCode: "TR.OHVPS.Resource.InvalidFormat" },
                "application/problem+json; charset=utf-8",
              );
            c.drmKod = null;
            gecis(c, "K");
            return yaz(r, 200, rizaDto(c));
          }
        }
        const sb = /^\/sahte-banka\/gkd\/([0-9a-f-]{36})$/.exec(salt);
        const c = sb ? [...banka.rizalar.values()].find((x) => x.rizaNo === sb[1]) : undefined;
        if (sb && c && q.method === "GET") {
          const drm = new URL(yol, "http://x").searchParams.get("drmKod") ?? "";
          return yaz(r, 200, sahteBankaSayfasi(c, drm), "text/html; charset=utf-8");
        }
        if (sb && c && q.method === "POST") {
          // Banka kullanıcıyı yönlendirmeli dönüşle döndürür (Mock HHS gibi 303).
          const u = new URL(c.redirectUri);
          u.searchParams.set("rizaNo", c.rizaNo);
          u.searchParams.set("drmKod", g.drmKod ?? "");
          if (g.karar === "onay") {
            banka.bankadaOnayla(c.id);
            u.searchParams.set("yetKod", (c.banka as { yetKod: string }).yetKod);
          } else {
            const kod = g.karar === "tckn" ? "08" : "13";
            banka.bankadaReddet(c.id, kod);
            u.searchParams.set("rizaDrm", "I");
            u.searchParams.set("rizaIptDtyKod", kod);
          }
          if (banka.hamBase64Donus) {
            // Bankanın kendi yazdığı adres: + kodlanmamış, tanımadığımız alanlar önde ve arada.
            const ham = [...u.searchParams].map(([k, v]) => `${k}=${encodeURIComponent(v).replace(/%2B/g, "+")}`);
            r.writeHead(303, { location: `${u.origin}${u.pathname}?islemTarihi=20261229&${ham[0]}&kanal=web&${ham.slice(1).join("&")}` });
          } else r.writeHead(303, { location: u.href });
          r.end();
          return;
        }
        return yaz(r, 200, { ulasilmamaliydi: anahtar });
      }
    }
  });
  await new Promise<void>((r, h) => {
    sunucu.once("error", h);
    sunucu.listen(port, "127.0.0.1", () => r());
  });
  durum.adres = `http://127.0.0.1:${(sunucu.address() as AddressInfo).port}`;
  return durum;
}

function kategoriBul(agac: KategoriDugumu[], id: number): Record<string, unknown> | null {
  for (const d of agac) {
    if (d.id === id) return { id: d.id, slug: d.slug, name: d.name, icon: null, parentId: null };
    for (const c of d.children) if (c.id === id) return { id: c.id, slug: c.slug, name: c.name, icon: null, parentId: d.id };
  }
  return null;
}

/** Liste filtresi altları da kapsar (ListTransactionsHandler). */
function kategoriKapsami(agac: KategoriDugumu[], id: number): Set<number> {
  const s = new Set([id]);
  for (const d of agac) if (d.id === id) for (const c of d.children) s.add(c.id);
  return s;
}
