import { describe, expect, it } from "vitest";
import { tutar } from "@/lib/bicim";
import { basarisizMetni, esitlemeOzeti, izlenenlerBitti, type Riza, sonEsitlemeMetni } from "@/lib/esitleme";
import { bolumle, nedenMetni, oneCikanlar, type Uyari, uyariIcerigi, uyariSirala } from "@/lib/uyarilar";
import { buEkranda, uyariHedefi } from "@/lib/uyariHedefleri";

let sira = 0;
const uyari = (o: Partial<Uyari> = {}): Uyari => ({
  id: `u${++sira}`,
  type: "negative_forecast",
  subtype: "total",
  severity: "warning",
  title: "Başlık",
  payload: {} as Uyari["payload"],
  createdAt: "2026-12-20T08:00:00Z",
  updatedAt: null,
  escalatedAt: null,
  resolvedAt: null,
  readAt: null,
  ...o,
});
const p = (v: unknown) => v as Uyari["payload"];

describe("sıralama ve öne çıkan", () => {
  it("şiddet önce, eşitse en yeni (yükselme anı öncelikli)", () => {
    const a = uyari({ severity: "warning", createdAt: "2026-12-20T08:00:00Z" });
    const b = uyari({ severity: "critical", createdAt: "2026-12-01T08:00:00Z" });
    const c = uyari({ severity: "warning", createdAt: "2026-12-10T08:00:00Z", escalatedAt: "2026-12-28T08:00:00Z" });
    const d = uyari({ severity: "info", createdAt: "2026-12-29T08:00:00Z" });
    const e = uyari({ severity: "bilinmeyen" as Uyari["severity"], createdAt: "2026-12-29T09:00:00Z" });
    expect(uyariSirala([a, b, c, d, e]).map((u) => u.id)).toEqual([b.id, c.id, a.id, d.id, e.id]);
  });

  it("öne çıkan + en çok iki diğeri; kapanmışlar sayılmaz", () => {
    const l = [uyari({ severity: "info" }), uyari({ severity: "critical" }), uyari(), uyari(), uyari({ resolvedAt: "2026-12-28T00:00:00Z", severity: "critical" })];
    const o = oneCikanlar(l);
    expect(o.one?.severity).toBe("critical");
    expect(o.digerleri).toHaveLength(2);
    expect(o.digerSayisi).toBe(3);
    expect(oneCikanlar([]).one).toBeNull();
  });

  it("bölümler: critical/warning şimdi, info bilgi, kapananlar en yeni önce", () => {
    const k1 = uyari({ resolvedAt: "2026-12-01T00:00:00Z" });
    const k2 = uyari({ resolvedAt: "2026-12-20T00:00:00Z", severity: "info" });
    const b = bolumle([uyari({ severity: "info" }), uyari({ severity: "critical" }), uyari(), k1, k2]);
    expect(b.simdi.map((u) => u.severity)).toEqual(["critical", "warning"]);
    expect(b.bilgi).toHaveLength(1);
    expect(b.kapanan.map((u) => u.id)).toEqual([k2.id, k1.id]);
  });
});

describe("payload okuma (Alerts.cs biçimleri)", () => {
  it("card_due_insufficient: açıklama, adımlar, tutarlar", () => {
    const i = uyariIcerigi(
      uyari({
        type: "card_due_insufficient",
        payload: p({ cardId: "k", dueDate: "2027-01-02", daysLeft: 2, remainingDebt: 12_400.5, status: "partial", payAmount: 8_000, shortfall: 4_400.5, steps: ["A hesabından 8.000 TL öde"], explanation: "Hesaplarındaki para yetmiyor." }),
      }),
    );
    expect(i.bolumler).toEqual([{ metin: "Hesaplarındaki para yetmiyor.", adimlar: ["A hesabından 8.000 TL öde"] }]);
    expect(i.ayrintilar).toEqual([
      { ad: "Son ödeme", deger: "2 Ocak" },
      { ad: "Kalan borç", deger: tutar(12_400.5) },
      { ad: "Ödenebilen", deger: tutar(8_000) },
      { ad: "Eksik", deger: tutar(4_400.5) },
    ]);
  });

  it("negative_forecast: metin + aktarımlar (metin ve adımlar)", () => {
    const i = uyariIcerigi(
      uyari({ payload: p({ text: "1 Ocak'ta eksiye düşebilir.", lowest: -2_600, lowestDate: "2027-01-01", firstNegative: "2027-01-01", transfers: [{ text: "B'den aktar", steps: ["FAST ile 2.600 TL"] }, "bozuk", null] }) }),
    );
    expect(i.bolumler).toEqual([{ metin: "1 Ocak'ta eksiye düşebilir.", adimlar: [] }, { metin: "B'den aktar", adimlar: ["FAST ile 2.600 TL"] }]);
    expect(i.ayrintilar.map((a) => a.ad)).toEqual(["İlk eksi gün", "En düşük bakiye"]);
  });

  it("kmh_in_use: kurtarma null olabilir", () => {
    const yok = uyariIcerigi(uyari({ type: "kmh_in_use", payload: p({ debt: 1_500, negativeDays: 4, interest: 12.3, rescue: null, explanation: "KMH'de." }) }));
    expect(yok.bolumler).toEqual([{ metin: "KMH'de.", adimlar: [] }]);
    expect(yok.ayrintilar.map((a) => a.ad)).toEqual(["KMH borcu", "Eksi gün", "Tahmini faiz"]);
    const var_ = uyariIcerigi(uyari({ type: "kmh_in_use", payload: p({ debt: 1_500, rescue: { explanation: "Aktar", steps: ["x"], gain: 40 } }) }));
    expect(var_.bolumler[0]).toEqual({ metin: "Aktar", adimlar: ["x"] });
    expect(var_.ayrintilar.at(-1)).toEqual({ ad: "Aktarımla kazanç", deger: tutar(40) });
  });

  it("abonelik, maaş, izin bitişi", () => {
    expect(uyariIcerigi(uyari({ type: "subscription_price_increase", payload: p({ oldAmount: 59.99, newAmount: 99, yearlyImpact: 468.12 }) })).ayrintilar).toHaveLength(3);
    expect(uyariIcerigi(uyari({ type: "salary_missing", payload: p({ expectedDate: "2026-12-15", expectedAmount: 42_000, daysLate: 6 }) })).ayrintilar.at(-1)).toEqual({ ad: "Gecikme", deger: "6 gün" });
    expect(uyariIcerigi(uyari({ type: "consent_expiring", payload: p({ erisimIzniSonTrh: "2027-01-05T00:00:00+03:00" }) })).ayrintilar).toEqual([{ ad: "İzin bitişi", deger: "5 Ocak" }]);
  });

  it("bilinmeyen tip, eksik ya da bozuk alan ekranı bozmaz", () => {
    for (const payload of [null, 3, "x", [], {}, { text: 5, steps: "a", transfers: {} }]) {
      for (const type of ["negative_forecast", "card_due_insufficient", "kmh_in_use", "yeni_tip"] as Uyari["type"][]) {
        expect(() => uyariIcerigi(uyari({ type, payload: p(payload) }))).not.toThrow();
      }
    }
    expect(uyariIcerigi(uyari({ type: "yeni_tip" as Uyari["type"], payload: p({ text: "gösterilmez" }) }))).toEqual({ bolumler: [], ayrintilar: [] });
    expect(nedenMetni({ type: "yeni_tip" as Uyari["type"], subtype: null })).toBeNull();
  });

  it("neden metni tip başına sabit; trend ayrı", () => {
    expect(nedenMetni({ type: "negative_forecast", subtype: "trend" })).toMatch(/hızla/);
    expect(nedenMetni({ type: "negative_forecast", subtype: "total" })).toMatch(/7 günde/);
  });

  it("hedef: KMH kullanımı KMH ayrıntısına, eksiye düşme Plan'a ilgili hesap seçili (W6); fiyat artışı ve maaş Takvim'de kalem açık (W7); izin bitişi bankanın ayrıntısına (W8)", () => {
    const k = uyariHedefi({ id: "abc", type: "kmh_in_use", severity: "warning" });
    expect(k).toEqual({ href: "/plan/kmh", etiket: "Çözümü gör" });
    expect(buEkranda(k)).toBe(false);
    const hesap = "0b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
    expect(uyariHedefi({ id: "n", type: "negative_forecast", severity: "warning", payload: { accountId: hesap } }).href).toBe(`/plan?hesap=${hesap}`);
    // Toplam (accountId null) ya da bozuk kimlik → hesap seçilmeden Plan
    expect(uyariHedefi({ id: "n", type: "negative_forecast", severity: "critical", payload: { accountId: null } }).href).toBe("/plan");
    expect(uyariHedefi({ id: "n", type: "negative_forecast", severity: "critical", payload: { accountId: "../x" } }).href).toBe("/plan");
    const kalem = "1b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
    expect(uyariHedefi({ id: "s", type: "salary_missing", severity: "info", payload: { itemId: kalem } })).toEqual({ href: `/takvim?kalem=${kalem}`, etiket: "Maaşı gör" });
    expect(uyariHedefi({ id: "p", type: "subscription_price_increase", severity: "info", payload: { itemId: kalem } }).href).toBe(`/takvim?kalem=${kalem}`);
    expect(uyariHedefi({ id: "s", type: "salary_missing", severity: "info" }).href).toBe("/takvim");
    expect(uyariHedefi({ id: "x", type: "consent_expiring", severity: "warning", payload: { hhsKod: "9003" } })).toEqual({ href: "/hesap?banka=9003", etiket: "İzni yenile" });
    expect(uyariHedefi({ id: "x", type: "consent_expiring", severity: "warning", payload: { hhsKod: "../x" } }).href).toBe("/hesap");
  });

  it("hedef: kart son ödemesi payload'daki karta (ödeme planı); cardId yoksa ya da bozuksa Uyarılar", () => {
    const kart = "0b9f6c1e-2d3a-4c5b-8e7f-1a2b3c4d5e6f";
    const h = uyariHedefi({ id: "a", type: "card_due_insufficient", severity: "critical", payload: { cardId: kart } });
    expect(h).toEqual({ href: `/kartlar/${kart}`, etiket: "Çözümü gör" });
    expect(buEkranda(h)).toBe(false);
    expect(uyariHedefi({ id: "a", type: "card_due_insufficient", severity: "critical", payload: {} }).href).toBe("/uyarilar#uyari-a");
    expect(uyariHedefi({ id: "a", type: "card_due_insufficient", severity: "critical", payload: { cardId: "../x" } }).href).toBe("/uyarilar#uyari-a");
    expect(uyariHedefi({ id: "a", type: "card_due_insufficient", severity: "critical" }).href).toBe("/uyarilar#uyari-a");
  });
});

// ---------------------------------------------------------------- eşitleme özeti

const riza = (o: Partial<Riza> = {}): Riza => ({
  id: `r${++sira}`,
  hhsKod: "9001",
  bankName: "Anadolu Bank",
  rizaDrm: "K",
  durum: "Yetkilendirildi",
  gkdYontem: "Y",
  rizaIptDtyKod: null,
  iptalNedeni: null,
  izinTurleri: [],
  erisimIzniSonTrh: null,
  createdAt: "2026-12-01T00:00:00Z",
  updatedAt: "2026-12-01T00:00:00Z",
  lastSync: { kind: "scheduled", status: "succeeded", startedAt: "2026-12-29T06:00:00Z", finishedAt: "2026-12-29T06:01:00Z" },
  syncedUntil: "2026-12-29T06:01:00Z",
  ...o,
});

describe("esitlemeOzeti", () => {
  it("bağlantı yok / kapalı / var", () => {
    expect(esitlemeOzeti([]).baglanti).toBe("yok");
    expect(esitlemeOzeti([riza({ rizaDrm: "B" })]).baglanti).toBe("yok");
    expect(esitlemeOzeti([riza({ rizaDrm: "I" }), riza({ rizaDrm: "S" })]).baglanti).toBe("kapali");
    expect(esitlemeOzeti([riza({ rizaDrm: "I" }), riza()]).baglanti).toBe("var");
  });

  it("en eski syncedUntil; başarısız banka adıyla", () => {
    const o = esitlemeOzeti([
      riza({ syncedUntil: "2026-12-29T07:42:00Z" }),
      riza({ bankName: "Ege Bank", syncedUntil: "2026-12-29T03:10:00Z", lastSync: { kind: "scheduled", status: "failed", startedAt: "2026-12-29T06:00:00Z", finishedAt: "2026-12-29T06:00:05Z" } }),
    ]);
    expect(o.enEski).toBe("2026-12-29T03:10:00Z");
    expect(o.basarisiz).toEqual(["Ege Bank"]);
    expect(basarisizMetni(o)).toBe("Ege Bank eşitlenemedi");
    expect(sonEsitlemeMetni(o, new Date("2026-12-29T10:00:00Z"))).toBe("Son eşitleme 06:10");
    expect(sonEsitlemeMetni(o, new Date("2026-12-30T10:00:00Z"))).toBe("Son eşitleme 29 Aralık 06:10");
  });

  it("ilk yükleme: hepsi ya da bir kısmı", () => {
    const ilk = riza({ bankName: "Marmara Bank", syncedUntil: null, lastSync: { kind: "backfill", status: "running", startedAt: "2026-12-29T06:00:00Z", finishedAt: null } });
    expect(esitlemeOzeti([ilk])).toMatchObject({ hepsiIlkYuklemede: true, suruyor: true, ilkYukleme: ["Marmara Bank"] });
    expect(esitlemeOzeti([ilk, riza()])).toMatchObject({ hepsiIlkYuklemede: false, ilkYukleme: ["Marmara Bank"] });
    expect(sonEsitlemeMetni(esitlemeOzeti([ilk]))).toBe("Eşitleniyor…");
  });

  it("izleme: yeni çalışma başladı ve bitti mi", () => {
    const r = riza();
    const once = new Map([[r.id, r.lastSync!.startedAt]]);
    expect(izlenenlerBitti([r], once)).toBe(false);
    const yeni: Riza = { ...r, lastSync: { kind: "user_refresh", status: "running", startedAt: "2026-12-29T10:00:00Z", finishedAt: null } };
    expect(izlenenlerBitti([yeni], once)).toBe(false);
    expect(izlenenlerBitti([{ ...yeni, lastSync: { ...yeni.lastSync!, status: "succeeded" } }], once)).toBe(true);
    expect(izlenenlerBitti([{ ...yeni, lastSync: { ...yeni.lastSync!, status: "failed" } }], once)).toBe(true);
  });
});
