import type { components } from "./api/sema";
import { tarih, tutar } from "./bicim";

/**
 * Bugün ekranının saf mantığı. İstemci para toplamaz, çıkarmaz, bölmez (plan §2.1): her tutar bir DTO alanı. Burada
 * yalnız hangi alanın hangi metinle gösterileceği, tarih aralıkları ve çizgideki yerleşim (piksel) hesaplanır.
 */
export type GunlukLimit = components["schemas"]["SafeToSpendDto"];
export type Yukumluluk = components["schemas"]["ObligationDto"];
export type Yukumlulukler = components["schemas"]["ObligationsDto"];
export type NakitOlayi = components["schemas"]["CashEventDto"];
export type Hareket = components["schemas"]["TransactionDto"];

// ---------------------------------------------------------------- büyük sayı

/**
 * Büyük sayının hâli (remainingToday hiç 0'ın altına inmez, bu yüzden hâller ayrı):
 *  - acik: ayrılan ödemeler gün başı nakdi aşıyor (deficit > 0, reserved > cashStartOfDay), kırmızı;
 *  - tampon: ödemelere para yetiyor, yalnız güvenlik payı tam ayrılamıyor (deficit > 0), kırmızı değil;
 *  - asildi: bugün limitten fazla harcandı (iki sayı yan yana, fark hesaplanmaz);
 *  - sifir: limit 0 (açık yok, bölününce kuruşa yetmiyor);
 *  - harcamaYok: limit var, bugün harcama yok;
 *  - normal.
 */
export type LimitHali = "acik" | "tampon" | "asildi" | "sifir" | "harcamaYok" | "normal";

export function limitHali(s: GunlukLimit): LimitHali {
  if (s.deficit > 0) return s.reserved > s.cashStartOfDay ? "acik" : "tampon";
  if (s.spentToday > s.dailyLimit) return "asildi";
  if (s.dailyLimit === 0) return "sifir";
  if (s.spentToday === 0) return "harcamaYok";
  return "normal";
}

/** Backend'in maaş günü kaynakları (Cashflow.cs PaydayResolver): setting → salary → transfer_in → rolling_30 (D18). */
export type MaasKaynagi = GunlukLimit["paydaySource"];

const MAAS = new Set(["setting", "salary"]);

/** "Maaşa N gün var." — bulunmamış bir maaş günü varmış gibi söylenmez. */
export function gunCumlesi(s: Pick<GunlukLimit, "paydaySource" | "days">): string {
  const n = s.days;
  switch (s.paydaySource) {
    case "salary":
      return n === 1 ? "Maaş yarın." : `Maaşa ${n} gün var.`;
    case "setting":
      return n === 1 ? "Maaş yarın (maaş günü ayarından)." : `Maaşa ${n} gün var (maaş günü ayarından).`;
    case "transfer_in":
      return n === 1 ? "Sonraki düzenli gelirin yarın." : `Sonraki düzenli gelirine ${n} gün var.`;
    case "rolling_30":
      return `Düzenli gelir bulunamadı; limit önümüzdeki ${n} güne bölündü.`;
    default:
      return `Limit ${n} güne bölündü.`;
  }
}

/** "Maaşa kadar" / "Sonraki düzenli gelirine kadar" / "Önümüzdeki 30 günde" / "{tarih} tarihine kadar". */
export function kadarIfadesi(s: Pick<GunlukLimit, "paydaySource" | "until" | "days">): string {
  if (MAAS.has(s.paydaySource)) return "Maaşa kadar";
  if (s.paydaySource === "transfer_in") return "Sonraki düzenli gelirine kadar";
  if (s.paydaySource === "rolling_30") return `Önümüzdeki ${s.days} günde`;
  return `${tarih(s.until, "gunAy")} tarihine kadar`;
}

/** Pencerenin alt başlığı: hangi güne kadar, kaç gün. */
export function donemCumlesi(s: Pick<GunlukLimit, "paydaySource" | "until" | "days">): string {
  const gun = `bugün dahil ${s.days} gün`;
  if (MAAS.has(s.paydaySource)) return `${tarih(s.until, "gunAy")} maaş gününe kadar, ${gun}.`;
  if (s.paydaySource === "transfer_in") return `${tarih(s.until, "gunAy")} düzenli gelir gününe kadar, ${gun}.`;
  if (s.paydaySource === "rolling_30") return `Düzenli gelir bulunamadı: önümüzdeki ${s.days} gün, bugün dahil.`;
  return `${gun[0]!.toLocaleUpperCase("tr-TR")}${gun.slice(1)}.`;
}

// ---------------------------------------------------------------- para çizgisi: istekler

/** /obligations en çok 90 gün (GetObligationsValidator 0–90). */
export const YUKUMLULUK_UFKU = 90;

/**
 * Çizgi bugünden maaştan önceki son güne kadar (until hariç; reserved de until − 1'e kadar). days = until − bugün
 * (bugün dahil), bu yüzden istenen ufuk days − 1; 90'ı aşarsa 90'da kesilir.
 */
export function yukumlulukGunu(s: Pick<GunlukLimit, "days">): number {
  return Math.min(YUKUMLULUK_UFKU, Math.max(0, s.days - 1));
}

export function cizgiKesik(s: Pick<GunlukLimit, "days">): boolean {
  return s.days - 1 > YUKUMLULUK_UFKU;
}

/** /forecast yalnız 30/60/90: maaş gününü kapsayan en küçüğü. */
export function tahminGunu(s: Pick<GunlukLimit, "days">): 30 | 60 | 90 {
  return s.days <= 30 ? 30 : s.days <= 60 ? 60 : 90;
}

/** Çizginin başlığı; tutar /obligations.totalKnown (çizgideki kalemlerin toplamı backend'den). */
export function cizgiBasligi(s: Pick<GunlukLimit, "paydaySource" | "until" | "days">, toplam: number, adet: number): string {
  const kadar = cizgiKesik(s) ? `${YUKUMLULUK_UFKU} gün içinde` : kadarIfadesi(s);
  return adet === 0 ? `${kadar} bilinen ödeme yok.` : `${kadar} ${tutar(toplam)} ödeme var`;
}

// ---------------------------------------------------------------- karşılama

/** kmh ve short risktir (kırmızı); covered_after_income ve unknown_account kendi metniyle, kırmızı değil. */
export function karsilama(o: Pick<Yukumluluk, "coverage" | "shortAmount" | "kmhInterest">): { metin: string | null; risk: boolean } {
  switch (o.coverage) {
    case "covered":
      return { metin: null, risk: false };
    case "covered_after_income":
      return { metin: "Gelirle karşılanır", risk: false };
    case "unknown_account":
      return { metin: "Hesabı bilinmiyor", risk: false };
    case "kmh":
      // ÖHVPS KMH limitini vermiyor: "KMH'ye düşer" denmez, limit yeterse (backend notu aynı mantıkla, tam cümle).
      return { metin: o.kmhInterest ? `KMH limitin yeterse ~${tutar(o.kmhInterest)} faiz` : "KMH limitin yeterse KMH'den", risk: true };
    case "short":
      return { metin: `${tutar(o.shortAmount)} eksik`, risk: true };
    default:
      return { metin: null, risk: false };
  }
}

// ---------------------------------------------------------------- para çizgisi: yerleşim

export type OlayTuru = "odeme" | "gelir" | "gecmis";

/** Çizgideki bir kalem; tutar biçimlenmiş metin (hesap yok). */
export interface CizgiOlayi {
  anahtar: string;
  /** yyyy-mm-dd (İstanbul günü). */
  gun: string;
  ad: string;
  tutar: string;
  tur: OlayTuru;
  risk: boolean;
  /** Kısa karşılama metni ya da not (renk tek başına anlam taşımaz). */
  durum: string | null;
  /** Backend'in tam notu (title ve ekran okuyucu metninde; görünen kısa etiket durum). */
  not?: string | null;
  /** Riskli ödemenin çözümü (W6): Plan, ödemenin hesabı seçili. */
  hedef?: string | null;
}

export interface CizgiIsareti {
  x: number;
  gun: string;
  risk: boolean;
  tur: OlayTuru;
}

export interface CizgiEtiketi {
  anahtar: string;
  /** Etiket kutusunun sol kenarı (px). */
  sol: number;
  sira: "ust" | "alt";
  hiza: "orta" | "sol" | "sag";
  olaylar: CizgiOlayi[];
}

export interface Yerlesim {
  genislik: number;
  bugunX: number;
  isaretler: CizgiIsareti[];
  etiketler: CizgiEtiketi[];
  /** "Bugün" etiketinin sol kenarı ve hizası. */
  bugun: { sol: number; hiza: "orta" | "sol" | "sag" };
}

export const CIZGI_KENAR = 12;
export const ETIKET_GENISLIGI = 132;

const gunNo = (g: string) => Date.UTC(+g.slice(0, 4), +g.slice(5, 7) - 1, +g.slice(8, 10)) / 86_400_000;

export function gunFarki(a: string, b: string): number {
  return Math.round(gunNo(b) - gunNo(a));
}

export function gunEkle(g: string, n: number): string {
  return new Date((gunNo(g) + n) * 86_400_000).toISOString().slice(0, 10);
}

/** Zaman damgasının İstanbul günü (yyyy-mm-dd). */
export function istanbulGunu(zaman: string): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Istanbul", year: "numeric", month: "2-digit", day: "2-digit" }).format(
    new Date(zaman),
  );
}

/**
 * Tarihe orantılı yerleşim. Aynı günün kalemleri tek işaret ve tek etiket; etiketler üst ve alt sıraya dağıtılır,
 * bir etiket iki sırada da komşusuyla çakışıyorsa son yerleşen etiketle birleşir ("3 ödeme, 12–14 Ocak").
 *  - basla/bit: çizginin ilk ve son günü (web: bugün → maaştan önceki son gün; mobil: geçmiş dahil);
 *  - genislik: web'de ölçülen genişlik; gunPx verilirse genişlik gün başına sabit (mobil, yana kayar).
 */
export function cizgiYerlesimi(
  olaylar: CizgiOlayi[],
  o: { basla: string; bit: string; bugun: string; genislik?: number; gunPx?: number; etiket?: number },
): Yerlesim {
  const lw = o.etiket ?? ETIKET_GENISLIGI;
  const aralik = Math.max(1, gunFarki(o.basla, o.bit));
  const genislik = o.gunPx ? aralik * o.gunPx + 2 * CIZGI_KENAR : Math.max(lw, o.genislik ?? 0);
  const x = (g: string) => CIZGI_KENAR + ((genislik - 2 * CIZGI_KENAR) * Math.min(aralik, Math.max(0, gunFarki(o.basla, g)))) / aralik;
  const kutu = (merkez: number) => {
    const sol = Math.min(Math.max(0, merkez - lw / 2), genislik - lw);
    return { sol, hiza: sol <= 0 ? ("sol" as const) : sol >= genislik - lw ? ("sag" as const) : ("orta" as const) };
  };

  // Gün → kalemler (tarih sırasıyla; aynı gün içinde gelen sırası korunur).
  const gunler = new Map<string, CizgiOlayi[]>();
  for (const e of [...olaylar].sort((a, b) => gunFarki(b.gun, a.gun))) {
    const l = gunler.get(e.gun);
    if (l) l.push(e);
    else gunler.set(e.gun, [e]);
  }
  const gruplar = [...gunler.entries()].map(([gun, l]) => ({ gun, x: x(gun), olaylar: l }));

  const isaretler: CizgiIsareti[] = gruplar.map((g) => ({
    x: g.x,
    gun: g.gun,
    risk: g.olaylar.some((e) => e.risk),
    tur: g.olaylar.every((e) => e.tur === "gecmis") ? "gecmis" : g.olaylar.every((e) => e.tur === "gelir") ? "gelir" : "odeme",
  }));

  // "Bugün" alt sırada sabit yer tutar.
  const bugunX = x(o.bugun);
  const bugun = kutu(bugunX);
  type Yer = { sol: number; sabit: boolean; etiket?: CizgiEtiketi; ilkX: number; sonX: number };
  const siralar: Record<"ust" | "alt", Yer[]> = { ust: [], alt: [{ sol: bugun.sol, sabit: true, ilkX: bugunX, sonX: bugunX }] };
  const cakisir = (sira: Yer[], sol: number) => sira.some((y) => Math.abs(y.sol - sol) < lw);
  const etiketler: CizgiEtiketi[] = [];

  let sayac = 0;
  for (const g of gruplar) {
    const k = kutu(g.x);
    const tercih: ("ust" | "alt")[] = sayac % 2 === 0 ? ["ust", "alt"] : ["alt", "ust"];
    const bos = tercih.find((s) => !cakisir(siralar[s], k.sol));
    if (bos) {
      const e: CizgiEtiketi = { anahtar: g.gun, sol: k.sol, sira: bos, hiza: k.hiza, olaylar: [...g.olaylar] };
      etiketler.push(e);
      siralar[bos].push({ sol: k.sol, sabit: false, etiket: e, ilkX: g.x, sonX: g.x });
      sayac++;
      continue;
    }
    // İki sırada da yer yok: en son yerleşen (en sağdaki) etiketle birleş; merkez grubun ortasına kayar (yalnız sağa,
    // aynı sıradaki soldaki komşudan uzaklaşır).
    const adaylar = (["ust", "alt"] as const).flatMap((s) => siralar[s].filter((y) => !y.sabit).map((y) => ({ s, y })));
    const hedef = adaylar.sort((a, b) => b.y.sonX - a.y.sonX)[0];
    if (!hedef) {
      const e: CizgiEtiketi = { anahtar: g.gun, sol: k.sol, sira: "ust", hiza: k.hiza, olaylar: [...g.olaylar] };
      etiketler.push(e);
      siralar.ust.push({ sol: k.sol, sabit: false, etiket: e, ilkX: g.x, sonX: g.x });
      continue;
    }
    const y = hedef.y;
    y.sonX = g.x;
    const yeni = kutu((y.ilkX + y.sonX) / 2);
    // Yeni yer aynı sıradaki bir komşuyla (ör. ortadaki "Bugün") çakışırsa etiket yerinde kalır.
    if (!cakisir(siralar[hedef.s].filter((z) => z !== y), yeni.sol)) {
      y.sol = yeni.sol;
      y.etiket!.sol = yeni.sol;
      y.etiket!.hiza = yeni.hiza;
    }
    y.etiket!.olaylar.push(...g.olaylar);
  }

  return { genislik, bugunX, isaretler, etiketler, bugun };
}

/** Etiketin görünen kısa metni: tek kalemde ad + tutar + gün; çok kalemde adet + gün aralığı (tutarlar toplanmaz). */
export function etiketOzeti(e: CizgiEtiketi): { baslik: string; tutar: string | null; gun: string; durum: string | null; risk: boolean } {
  const ilk = e.olaylar[0]!;
  const son = e.olaylar[e.olaylar.length - 1]!;
  const risk = e.olaylar.some((x) => x.risk);
  const gun =
    ilk.gun === son.gun ? tarih(ilk.gun, "gunAy") : gunAraligi(ilk.gun, son.gun);
  if (e.olaylar.length === 1) return { baslik: ilk.ad, tutar: ilk.tutar, gun, durum: ilk.durum, risk };
  const hepsiOdeme = e.olaylar.every((x) => x.tur !== "gelir");
  const riskli = e.olaylar.filter((x) => x.risk).length;
  return {
    baslik: `${e.olaylar.length} ${hepsiOdeme ? "ödeme" : "kalem"}`,
    tutar: null,
    gun,
    durum: riskli ? `${riskli} tanesi karşılanmıyor` : null,
    risk,
  };
}

/** "12–14 Ocak" ya da "30 Aralık – 2 Ocak". */
export function gunAraligi(a: string, b: string): string {
  const ayA = a.slice(0, 7);
  const ayB = b.slice(0, 7);
  if (ayA === ayB) return `${+a.slice(8, 10)}–${tarih(b, "gunAy")}`;
  return `${tarih(a, "gunAy")} – ${tarih(b, "gunAy")}`;
}

/** Ekran okuyucu ve liste metni: "Kira, 14.500,00 ₺, 1 Ocak, KMH'ye düşer". */
export function olayMetni(e: CizgiOlayi): string {
  const tur = e.tur === "gelir" ? "gelir" : e.tur === "gecmis" ? "ödendi" : null;
  return [e.ad, e.tutar, tarih(e.gun, "gunAy"), tur, e.durum, e.not].filter(Boolean).join(", ");
}

// ---------------------------------------------------------------- olaylara dönüştürme

export function yukumlulukOlayi(o: Yukumluluk, i: number): CizgiOlayi {
  const k = karsilama(o);
  return {
    anahtar: `y${i}:${o.date}:${o.recurringItemId ?? o.cardId ?? o.label}`,
    gun: o.date,
    ad: o.label,
    tutar: tutar(o.known),
    tur: "odeme",
    risk: k.risk,
    durum: k.metin ?? o.note ?? null,
    not: k.metin ? (o.note ?? null) : null,
    hedef: k.risk ? (o.accountId ? `/plan?hesap=${o.accountId}` : "/plan") : null,
  };
}

export function gelirOlayi(e: NakitOlayi, i: number): CizgiOlayi {
  return { anahtar: `g${i}:${e.date}`, gun: e.date, ad: e.label, tutar: tutar(e.amount, { isaret: true }), tur: "gelir", risk: false, durum: null };
}

/** Düzenli kaleme bağlı geçmiş hareket (mobil çizginin solu). Ödemeler işaretsiz, gelirler "+". */
export function gecmisOlayi(h: Hareket): CizgiOlayi {
  return {
    anahtar: `h:${h.kind}:${h.id}`,
    gun: istanbulGunu(h.occurredAt),
    ad: h.title,
    tutar: tutar(h.amount, { isaret: h.direction === "A", paraBirimi: h.currency }),
    tur: "gecmis",
    risk: false,
    durum: null,
  };
}
