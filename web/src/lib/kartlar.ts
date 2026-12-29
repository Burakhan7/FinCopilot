import type { components } from "./api/sema";

/**
 * Kartlar ekranının istemci tarafı (W5): tutar ayrıştırma, kart yüzü ve ödeme planı hâlleri, yaklaşık değerler. İstemci
 * para hesaplamaz; her tutar bir DTO alanı (kalan limit, kalan borç, asgari, faiz backend'den, kaynakları tek: CardStates).
 */
export type KartDongusu = components["schemas"]["CardCycleDto"];
export type Kart = components["schemas"]["CardDto"];
export type KartOnerisi = components["schemas"]["CardRecommendationDto"];
export type KartSecimi = components["schemas"]["CardChoiceDto"];
export type OdemePlani = components["schemas"]["PaymentPlanDto"];
export type TaksitTakvimi = components["schemas"]["InstallmentScheduleDto"];
export type TaksitDonemi = components["schemas"]["InstallmentPeriodDto"];

/** Backend sınırı (RecommendCardValidator). */
export const TUTAR_EN_COK = 100_000_000;
export const TAKSIT_EN_COK = 36;
/** Son ödemeye bu kadar gün (ve altı) kala, borç varsa kırmızı (uyarılarla aynı pencere, kararlar 29.12.2026). */
export const YAKIN_GUN = 3;
export const ONERI_BEKLEME_MS = 400;

// ---------------------------------------------------------------- tutar

export type TutarSonucu = { tur: "bos" } | { tur: "tamam"; deger: number } | { tur: "hata"; metin: string };

const TR_BINLIKLI = /^\d{1,3}(\.\d{3})+(,\d{1,2})?$/;
const TR_DUZ = /^\d+(,\d{1,2})?$/;
/** "6000.50", "6.5": noktadan sonra 1–2 hane kuruş gibi duruyor; Türkçede nokta binliktir, sessizce 600050 yapılmaz. */
const NOKTALI_KURUS = /^\d+\.\d{1,2}$/;

/**
 * Türkçe tutar: "6000", "6.000", "6.000,50", "6000,5"; ₺ ve boşluklar yok sayılır. Nokta yalnız üçlü gruplarda (binlik),
 * kuruş virgülle ve en çok 2 hane. Eksi, sıfır ve backend sınırının üstü hata.
 */
export function tutarAyristir(girdi: string): TutarSonucu {
  const m = girdi.replace(/[₺\s\u00a0]/g, "").replace(/TL$/i, "");
  if (m === "") return { tur: "bos" };
  if (/^[-−]/.test(m)) return { tur: "hata", metin: "Tutar sıfırdan büyük olmalı." };
  if (NOKTALI_KURUS.test(m)) return { tur: "hata", metin: "Kuruş için virgül kullan: 6.000,50 gibi." };
  if (!TR_BINLIKLI.test(m) && !TR_DUZ.test(m)) return { tur: "hata", metin: "Tutarı 6.000 ya da 6.000,50 gibi yaz." };
  const deger = Number(m.replace(/\./g, "").replace(",", "."));
  if (!(deger > 0)) return { tur: "hata", metin: "Tutar sıfırdan büyük olmalı." };
  if (deger > TUTAR_EN_COK) return { tur: "hata", metin: "Tutar en çok 100.000.000 ₺ olabilir." };
  return { tur: "tamam", deger };
}

/** Öneri tarihi: bugün ile bir yıl sonrası (backend: bugün + 365 gün). */
export function tarihSiniri(bugun: string): { en: string; enCok: string } {
  const [y, a, g] = bugun.split("-").map(Number);
  return { en: bugun, enCok: new Date(Date.UTC(y!, a! - 1, g! + 365)).toISOString().slice(0, 10) };
}

// ---------------------------------------------------------------- kartları ayırma

/** Kredi kartları backend sırasıyla (/cards/cycles); sanallar ayrı ve küçük (limit/borç asıl kartla paylaşılabilir). */
export function kartlariAyir(donguler: KartDongusu[]): { asil: KartDongusu[]; sanal: KartDongusu[] } {
  return { asil: donguler.filter((d) => !d.isVirtual), sanal: donguler.filter((d) => d.isVirtual) };
}

/** Banka ve ön ödemeli kartlar /cards'tan (kredi kartları /cards/cycles'ta). */
export const bankaKartlari = (kartlar: Kart[]) => kartlar.filter((k) => k.kartTipi !== "K");

/** Kart yüzü rengi sırayla mavi, lacivert (banka rengi yok). */
export const yuzRengi = (sira: number) => (sira % 2 === 0 ? "mavi" : "lacivert");

/** Doluluk çubuğu (yalnız görsel, yazılmaz): kullanılan / toplam, 0–1. Limit bilinmiyorsa null. */
export function doluluk(d: Pick<KartDongusu, "creditLimit" | "availableLimit">): number | null {
  if (d.creditLimit === null || d.availableLimit === null || d.creditLimit <= 0) return null;
  return Math.min(1, Math.max(0, 1 - d.availableLimit / d.creditLimit));
}

// ---------------------------------------------------------------- kart yüzü hâli

export type YuzHali =
  | { tur: "ekstreYok"; ilkKesim: string | null }
  | { tur: "gecikme"; dueDate: string }
  | { tur: "faizIsliyor"; dueDate: string }
  | { tur: "yakin"; dueDate: string; gun: number }
  | { tur: "uzak"; dueDate: string; gun: number }
  | { tur: "odendi"; sonraki: string | null; fazla: boolean };

/**
 * Kartın son ödeme durumu. Kırmızı yalnız gecikme (overdue: kalan asgari ödenmemiş) ve borç varken son ödemeye ≤ 3 gün.
 * Son ödeme geçti, asgari ödendi, borç kaldı → nötr "Kalan borca faiz işliyor". Borç 0 → "Ödendi" (fazla ödemede eksi ekstre).
 */
export function yuzHali(d: KartDongusu, bugun: string): YuzHali {
  if (!d.hasStatement || !d.dueDate) return { tur: "ekstreYok", ilkKesim: d.nextStatementDate };
  if (d.overdue) return { tur: "gecikme", dueDate: d.dueDate };
  if (d.remainingDebt > 0 && d.dueDate < bugun) return { tur: "faizIsliyor", dueDate: d.dueDate };
  if (d.remainingDebt > 0 && d.upcomingDueDate && d.daysUntilDue !== null)
    return d.daysUntilDue <= YAKIN_GUN
      ? { tur: "yakin", dueDate: d.upcomingDueDate, gun: d.daysUntilDue }
      : { tur: "uzak", dueDate: d.upcomingDueDate, gun: d.daysUntilDue };
  return { tur: "odendi", sonraki: d.upcomingDueDate, fazla: (d.periodDebt ?? 0) < 0 };
}

export const kirmiziMi = (h: YuzHali) => h.tur === "gecikme" || h.tur === "yakin";

/** "bugün", "yarın", "3 gün". */
export const gunMetni = (gun: number) => (gun <= 0 ? "bugün" : gun === 1 ? "yarın" : `${gun} gün`);

/** Kısmen ödenmiş: ekstre borcu ile kalan borç ikisi de yazılır. */
export const kismenOdendi = (d: Pick<KartDongusu, "periodDebt" | "remainingDebt">) =>
  d.periodDebt !== null && d.remainingDebt > 0 && d.remainingDebt < d.periodDebt;

// ---------------------------------------------------------------- yaklaşık değerler

/** Hesaplanan ya da yaklaşık alanlar ve kısa açıklamaları (ekranda "yaklaşık" etiketiyle). */
export function yaklasiklar(d: KartDongusu): { alan: "limit" | "asgari" | "kalan" | "tarih" | "faiz"; metin: string }[] {
  const o: { alan: "limit" | "asgari" | "kalan" | "tarih" | "faiz"; metin: string }[] = [];
  if (d.limitSource === "calculated") o.push({ alan: "limit", metin: "Kullanılabilir limit bankadan gelmedi; borç ve taksitlerden hesaplandı." });
  if (d.minPaymentSource === "calculated") o.push({ alan: "asgari", metin: "Asgari ödeme ekstrede yoktu; BDDK oranıyla hesaplandı." });
  if (d.remainingDebtSource === "calculated" || d.remainingMinPaymentSource === "calculated")
    o.push({ alan: "kalan", metin: "Kalan borç bankadan gelmedi; ekstreden sonraki kart ödemeleri düşülerek hesaplandı." });
  if (d.nextDatesSource === "calculated") o.push({ alan: "tarih", metin: "Sıradaki kesim ve son ödeme günü son ekstreden hesaplandı." });
  if (d.parametersApproximate) o.push({ alan: "faiz", metin: "Faiz oranlarının bugün için güncel değeri yok; en yakın değerlerle hesaplandı." });
  return o;
}

// ---------------------------------------------------------------- ödeme planı hâli

export type PlanHali = {
  tur: OdemePlani["status"] | "ekstreYok";
  baslik: string;
  renk: "notr" | "mavi" | "kirmizi";
};

/**
 * Ödeme planının hâli (plan tablosu, W5): paid nötr, full mavi (adımlardan biri başka bankadan aktarımsa "Aktarımla…",
 * yalnız "ödeyebilirsin" görüp bir şey yapmayan için ödeme gerçekleşmez), full_after_income sakin mavi, partial ve
 * shortfall kırmızı. Gecikme (overdue) ayrı şerit, bu hâlin üstünde.
 */
export function planHali(p: Pick<OdemePlani, "status" | "statementDate" | "steps">): PlanHali {
  if (!p.statementDate) return { tur: "ekstreYok", baslik: "Henüz ekstre yok", renk: "notr" };
  switch (p.status) {
    case "paid":
      return { tur: "paid", baslik: "Bu ekstrenin borcu yok", renk: "notr" };
    case "full":
      return {
        tur: "full",
        baslik: p.steps.some((s) => s.transfer) ? "Aktarımla tamamını ödeyebilirsin" : "Tamamını ödeyebilirsin",
        renk: "mavi",
      };
    case "full_after_income":
      return {
        tur: "full_after_income",
        baslik: p.steps.some((s) => s.transfer) ? "Gelir gelince aktarımla tamamını ödeyebilirsin" : "Gelir gelince tamamını ödeyebilirsin",
        renk: "mavi",
      };
    case "partial":
      return { tur: "partial", baslik: "Tamamı yetmiyor", renk: "kirmizi" };
    case "shortfall":
      return { tur: "shortfall", baslik: "Asgari ödeme karşılanamıyor", renk: "kirmizi" };
  }
}

/** Kartın sıradaki ekstresine (açık dönem) girecek taksitler: taksit takviminde bu kartın 0. dönemi. */
export function siradakiTaksitler(t: TaksitTakvimi, kartId: string): TaksitDonemi | null {
  for (const ay of t.months) for (const d of ay.cards) if (d.cardId === kartId && d.period === 0) return d;
  return null;
}
