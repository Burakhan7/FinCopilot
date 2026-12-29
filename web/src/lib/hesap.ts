import type { components } from "./api/sema";
import type { ConsentDto } from "./banka";
import { tarih } from "./bicim";
import { gunFarki, istanbulGunu } from "./bugun";

/** Hesap ekranı (W8): bağlı bankalar, izin ayrıntısı, kategori kuralları. İstemci yalnız gösterir, hesaplamaz. */
export type KategoriKurali = components["schemas"]["CategoryRuleDto"];

/** Bu kadar gün ya da daha az kaldıysa kırmızı etiket ve "İzni yenile" (backend `consent_expiring` 7 gün kala). */
export const YENILEME_ESIGI_GUN = 7;

/** İzin türleri sade Türkçe (ÖHVPS HBH izin kodları; docs/ohvps-hesap-bilgisi-referans.md). Kod ekranda görünmez. */
export const IZIN_ADLARI: Record<string, string> = {
  "01": "Hesaplarının adı ve numarası",
  "02": "Hesaplarının ayrıntıları",
  "03": "Bakiyelerin",
  "04": "Hesap hareketlerin",
  "05": "Hesap hareketlerinin ayrıntıları",
  "06": "Bakiye değişince anlık bildirim",
  "07": "Kartlarının adı ve son dört hanesi",
  "08": "Kart ayrıntıları (limit, ekstre, son ödeme)",
  "09": "Kart hareketlerin",
};

/** Bilinen izinler kod sırasıyla; bilinmeyen kod gösterilmez (kod ekrana çıkmaz). */
export function izinAdlari(kodlar: readonly string[]): string[] {
  return [...new Set(kodlar)]
    .sort()
    .map((k) => IZIN_ADLARI[k])
    .filter((a): a is string => !!a);
}

/** İznin bitişine kalan takvim günü (İstanbul günü; bugün biterse 0, geçtiyse eksi). Bitiş yoksa null. */
export function kalanGun(bitis: string | null, simdi: Date = new Date()): number | null {
  if (!bitis) return null;
  const bitisGunu = /^\d{4}-\d{2}-\d{2}$/.test(bitis) ? bitis : istanbulGunu(bitis);
  return gunFarki(istanbulGunu(simdi.toISOString()), bitisGunu);
}

export const yenilemeGerekli = (gun: number | null) => gun !== null && gun <= YENILEME_ESIGI_GUN;

/** "12 gün kaldı" / "Bugün bitiyor" / "Süresi doldu". */
export function kalanMetni(gun: number): string {
  if (gun < 0) return "Süresi doldu";
  if (gun === 0) return "Bugün bitiyor";
  return `${gun} gün kaldı`;
}

/** "24 Haziran 2027" (tarih eki yerine "tarihinde/tarihine kadar" kullanılır). */
export const tamTarih = (z: string | null) => (z ? `${tarih(z, "gunAy")} ${tarih(z, "kisa").slice(-4)}` : "—");

/** Son eşitleme: sürüyorsa, başarısızsa ya da zamanı (bugünse saat, değilse gün + saat). */
export function esitlemeMetni(r: ConsentDto, simdi: Date = new Date()): string {
  if (r.lastSync?.status === "running") return "eşitleniyor";
  if (r.lastSync && (r.lastSync.status === "failed" || r.lastSync.status === "quota" || r.lastSync.status === "revoked"))
    return "son eşitleme başarısız";
  if (!r.syncedUntil) return "henüz eşitlenmedi";
  const bugun = tarih(simdi, "kisa") === tarih(r.syncedUntil, "kisa");
  return `eşitleme ${tarih(r.syncedUntil, bugun ? "saat" : "tarihSaat")}`;
}

export interface BaglantiGruplari {
  /** Bağlı (K) ya da onayı bekleyen (B/Y) bankalar: banka başına bir satır (K öncelikli). */
  acik: ConsentDto[];
  /** Hiç açık bağlantısı kalmayan bankaların en yeni kapanmış (I/S) bağlantısı. Banka bağlıysa kapanmışlar görünmez. */
  kapali: ConsentDto[];
}

const acikMi = (r: ConsentDto) => r.rizaDrm === "K" || r.rizaDrm === "B" || r.rizaDrm === "Y";

export function baglantiGruplari(rizalar: readonly ConsentDto[]): BaglantiGruplari {
  const bankalar = new Map<string, ConsentDto[]>();
  for (const r of rizalar) bankalar.set(r.hhsKod, [...(bankalar.get(r.hhsKod) ?? []), r]);
  const acik: ConsentDto[] = [];
  const kapali: ConsentDto[] = [];
  const yeni = (a: ConsentDto, b: ConsentDto) => Date.parse(b.createdAt) - Date.parse(a.createdAt);
  for (const liste of bankalar.values()) {
    const sirali = [...liste].sort(yeni);
    const k = sirali.find((r) => r.rizaDrm === "K");
    const a = k ?? sirali.find(acikMi);
    if (a) acik.push(a);
    else kapali.push(sirali[0]!);
  }
  const ada = (a: ConsentDto, b: ConsentDto) => a.bankName.localeCompare(b.bankName, "tr-TR");
  return { acik: acik.sort(ada), kapali: kapali.sort(ada) };
}

/** Yenileme dönüşü: bankanın bağlı izni varsa sonuç, yoksa bağlantı koptu. */
export function yenilemeMesaji(sonuc: string | null, r: ConsentDto | undefined): { tur: "bilgi" | "hata"; metin: string } | null {
  if (sonuc !== "tamam" && sonuc !== "iptal") return null;
  if (r?.rizaDrm === "K") {
    if (sonuc === "tamam") return { tur: "bilgi", metin: `İznin ${tamTarih(r.erisimIzniSonTrh)} tarihine kadar yenilendi.` };
    return { tur: "bilgi", metin: "Yenileme tamamlanmadı. Eski iznin devam ediyor." };
  }
  return {
    tur: "hata",
    metin: "Bağlantı koptu: yeni izin tamamlanamadı ve eski izin kapandı. Kaydedilmiş geçmişin silinmedi; yeniden bağlayınca geri gelir.",
  };
}

/** Kuralın anahtarı ne (CategoryRules.UserRuleKeys: işyeri kimliği / işyeri adı → işyeri; IBAN / karşı taraf → kişi). */
export function kuralTuru(keyType: string): string {
  switch (keyType) {
    case "merchant":
    case "merchantName":
      return "İşyeri";
    case "iban":
    case "counterparty":
      return "Kişi";
    default:
      return "Açıklama";
  }
}

/** "Yeme-içme · İşyeri · 23 hareket" (giden harcama; gelen yönde "gelen" eklenir). */
export function kuralAltMetni(k: KategoriKurali): string {
  const yon = k.direction === "A" ? " · gelen" : "";
  return `${k.category.name} · ${kuralTuru(k.keyType)}${yon} · ${k.rows} hareket`;
}

/** Kural silinince: kaç hareket otomatik kategoriye döndü (backend `reset`). */
export function kuralSilindiMetni(ad: string, reset: number): string {
  if (reset === 0) return `${ad} kuralı silindi. Değişen hareket olmadı.`;
  return `${ad} kuralı silindi. ${reset} hareket otomatik kategoriye döndü.`;
}

/** Kaldırma onayı: doğru olanı söyler (D23). */
export const KALDIRMA_METNI = [
  "Bu bankadan yeni hareket ve bakiye gelmez; banka iznin iptal edilir.",
  "Bu bankanın hesapları ve kartları günlük limitten, tahminden ve ödeme planından çıkar.",
  "Kaydedilmiş geçmişin silinmez; bankayı yeniden bağlarsan hareketlerin ve düzeltmelerin geri gelir.",
] as const;

/** "+905321234567" → "+90 532 123 45 67" (kendi numarası, Hesap'ta tam gösterilir). */
export function telefonBicimi(e164: string): string {
  const d = e164.replace(/^\+90/, "");
  if (!/^\d{10}$/.test(d)) return e164;
  return `+90 ${d.slice(0, 3)} ${d.slice(3, 6)} ${d.slice(6, 8)} ${d.slice(8)}`;
}

const HHS_KOD = /^[0-9A-Za-z]{1,16}$/;
export const hhsKodMu = (v: unknown): v is string => typeof v === "string" && HHS_KOD.test(v);

/** Ayrıntıdaki "Son eşitleme" değeri: "Bugün 10:42", "28 Aralık 12:00", "Sürüyor", "Başarısız", "Henüz yok". */
export function sonEsitlemeDegeri(r: ConsentDto, simdi: Date = new Date()): string {
  if (r.lastSync?.status === "running") return "Sürüyor";
  if (r.lastSync && (r.lastSync.status === "failed" || r.lastSync.status === "quota" || r.lastSync.status === "revoked")) return "Başarısız";
  if (!r.syncedUntil) return "Henüz yok";
  const bugun = tarih(simdi, "kisa") === tarih(r.syncedUntil, "kisa");
  return bugun ? `Bugün ${tarih(r.syncedUntil, "saat")}` : tarih(r.syncedUntil, "tarihSaat");
}
