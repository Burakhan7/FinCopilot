import { describe, expect, it } from "vitest";
import type { ConsentDto } from "@/lib/banka";
import {
  IZIN_ADLARI,
  type KategoriKurali,
  baglantiGruplari,
  esitlemeMetni,
  izinAdlari,
  kalanGun,
  kalanMetni,
  kuralAltMetni,
  kuralSilindiMetni,
  telefonBicimi,
  yenilemeGerekli,
  yenilemeMesaji,
} from "@/lib/hesap";
import { seciliyiGoster } from "@/components/Kabuk/MenuBaglantilari";

const r = (o: Partial<ConsentDto>) =>
  ({
    id: crypto.randomUUID(), hhsKod: "9001", bankName: "Anadolu Bank", rizaDrm: "K", rizaIptDtyKod: null, iptalNedeni: null,
    createdAt: "2026-07-01T10:00:00Z", erisimIzniSonTrh: "2027-06-28T10:00:00+03:00", lastSync: null, syncedUntil: null, izinTurleri: [], ...o,
  }) as ConsentDto;

describe("bağlı bankalar (W8)", () => {
  it("banka başına bir satır, K öncelikli; kapanmışlar yalnız açık bağlantısı kalmayan bankada", () => {
    const g = baglantiGruplari([
      r({ hhsKod: "9002", bankName: "Ege Bank", rizaDrm: "K", createdAt: "2026-07-01T00:00:00Z" }),
      r({ hhsKod: "9002", bankName: "Ege Bank", rizaDrm: "B", createdAt: "2026-12-29T00:00:00Z" }),
      r({ hhsKod: "9002", bankName: "Ege Bank", rizaDrm: "I", rizaIptDtyKod: "13", createdAt: "2026-12-28T00:00:00Z" }),
      r({ hhsKod: "9001", bankName: "Anadolu Bank", rizaDrm: "I", rizaIptDtyKod: "03", createdAt: "2026-10-01T00:00:00Z" }),
      r({ hhsKod: "9001", bankName: "Anadolu Bank", rizaDrm: "S", createdAt: "2026-06-01T00:00:00Z" }),
      r({ hhsKod: "9003", bankName: "Marmara Bank", rizaDrm: "B", createdAt: "2026-12-29T00:00:00Z" }),
    ]);
    expect(g.acik.map((x) => [x.hhsKod, x.rizaDrm])).toEqual([["9002", "K"], ["9003", "B"]]);
    expect(g.kapali.map((x) => [x.hhsKod, x.rizaIptDtyKod])).toEqual([["9001", "03"]]);
  });

  it("kalan gün İstanbul gününe göre; 7 ve altı yenileme", () => {
    const simdi = new Date("2026-12-30T22:30:00Z"); // İstanbul'da 31 Aralık 01:30
    expect(kalanGun("2027-01-07T00:00:00+03:00", simdi)).toBe(7);
    expect(kalanGun("2027-01-07", simdi)).toBe(7);
    expect(kalanGun("2026-12-31T23:00:00+03:00", simdi)).toBe(0);
    expect(kalanGun(null, simdi)).toBeNull();
    expect([7, 8, 0, -1, null].map((g) => yenilemeGerekli(g))).toEqual([true, false, true, true, false]);
    expect([12, 0, -2].map(kalanMetni)).toEqual(["12 gün kaldı", "Bugün bitiyor", "Süresi doldu"]);
  });

  it("son eşitleme: sürüyor, başarısız, bugünse saat", () => {
    const simdi = new Date("2026-12-30T09:00:00Z");
    expect(esitlemeMetni(r({ syncedUntil: "2026-12-30T07:42:00Z" }), simdi)).toBe("eşitleme 10:42");
    expect(esitlemeMetni(r({ lastSync: { kind: "scheduled", status: "running", startedAt: "x", finishedAt: null } }), simdi)).toBe("eşitleniyor");
    expect(esitlemeMetni(r({ lastSync: { kind: "scheduled", status: "quota", startedAt: "x", finishedAt: "x" }, syncedUntil: "2026-12-30T07:42:00Z" }), simdi)).toBe(
      "son eşitleme başarısız",
    );
  });

  it("izinler sade Türkçe, kod sırasıyla, bilinmeyen kod ekrana çıkmaz", () => {
    expect(izinAdlari(["09", "01", "03", "99", "01"])).toEqual([IZIN_ADLARI["01"], IZIN_ADLARI["03"], IZIN_ADLARI["09"]]);
    expect(Object.values(IZIN_ADLARI).some((a) => /\d{2}/.test(a))).toBe(false);
  });

  it("yenileme dönüşü: bağlıysa yeni bitiş ya da eski izin sürer; bağlı değilse bağlantı koptu", () => {
    const k = r({ erisimIzniSonTrh: "2027-06-28T10:00:00+03:00" });
    expect(yenilemeMesaji("tamam", k)).toEqual({ tur: "bilgi", metin: "İznin 28 Haziran 2027 tarihine kadar yenilendi." });
    expect(yenilemeMesaji("iptal", k)?.metin).toMatch(/Eski iznin devam ediyor/);
    expect(yenilemeMesaji("iptal", undefined)).toMatchObject({ tur: "hata", metin: expect.stringMatching(/Bağlantı koptu/) });
    expect(yenilemeMesaji(null, k)).toBeNull();
  });
});

describe("kategori kuralları ve profil", () => {
  const kural = (o: Partial<KategoriKurali>) =>
    ({ id: "k", keyType: "merchantName", label: "KÖŞEBAŞI KAHVE", direction: "B", rows: 23, category: { id: 5, slug: "yeme-icme", name: "Yeme-içme" }, ...o }) as KategoriKurali;

  it("işyeri ya da kişi, kategori, etkilenen hareket; silince reset sayısı", () => {
    expect(kuralAltMetni(kural({}))).toBe("Yeme-içme · İşyeri · 23 hareket");
    expect(kuralAltMetni(kural({ keyType: "iban", direction: "A", rows: 4 }))).toBe("Yeme-içme · Kişi · gelen · 4 hareket");
    expect(kuralSilindiMetni("KÖŞEBAŞI KAHVE", 23)).toBe("KÖŞEBAŞI KAHVE kuralı silindi. 23 hareket otomatik kategoriye döndü.");
    expect(kuralSilindiMetni("X", 0)).toMatch(/Değişen hareket olmadı/);
  });

  it("telefon biçimi", () => {
    expect(telefonBicimi("+905000000528")).toBe("+90 500 000 05 28");
    expect(telefonBicimi("bilinmiyor")).toBe("bilinmiyor");
  });
});

describe("menü: seçili sekme görünür (390 px)", () => {
  const kutu = (sol: number, genislik: number) => ({ getBoundingClientRect: () => ({ left: sol }), offsetWidth: genislik }) as unknown as HTMLElement;
  it("yalnız menünün scrollLeft'i değişir; zaten görünürse dokunulmaz", () => {
    const menu = { scrollLeft: 0, clientWidth: 350, getBoundingClientRect: () => ({ left: 0 }) } as unknown as HTMLElement;
    seciliyiGoster(menu, kutu(380, 60)); // Takvim sağda kesik
    expect(menu.scrollLeft).toBe(380 + 60 - 350 + 16);
    const once = menu.scrollLeft;
    seciliyiGoster(menu, kutu(100, 60)); // görünür alanda
    expect(menu.scrollLeft).toBe(once);
  });
});
