import { describe, expect, it } from "vitest";
import { apiHatasi, apiHatasiMi, dogrulamaHatasiMi, problemMi, yanittanHata, type ProblemDetails, type ValidationProblemDetails } from "@/lib/hata";

describe("ApiHatasi", () => {
  it("ProblemDetails + code", () => {
    const h = apiHatasi(401, { status: 401, title: "PIN hatalı. 4 deneme hakkın kaldı.", code: "invalid_pin" });
    expect(h).toEqual({
      durum: 401, kod: "invalid_pin", baslik: "PIN hatalı. 4 deneme hakkın kaldı.", ayrinti: null, alanlar: {}, bankaKodu: null, izNo: null,
    });
    expect(apiHatasiMi(h)).toBe(true);
  });

  it("doğrulama hatası: ilk alan mesajı başlık olur", () => {
    const govde: ValidationProblemDetails = {
      title: "Doğrulama hatası", status: 400, errors: { Tckn: ["T.C. kimlik no 11 haneli olmalı."], Pin: ["Zorunlu"] },
    };
    expect(dogrulamaHatasiMi(govde)).toBe(true);
    const h = apiHatasi(400, govde);
    expect(h.kod).toBe("validation");
    expect(h.baslik).toBe("T.C. kimlik no 11 haneli olmalı.");
    expect(h.alanlar.Pin).toEqual(["Zorunlu"]);
  });

  it("banka hatası ve iz numarası (üretilen ProblemDetails tipi)", () => {
    const govde: ProblemDetails = {
      type: "https://tools.ietf.org/html/rfc9110#section-15.6.3", title: "Bankaya ulaşırken bir sorun oluştu.", status: 502,
      detail: "Zaman aşımı", code: "bank_error", bankErrorCode: "TR.OHVPS.Server.InternalError", traceId: "00-abc-01",
    };
    const h = apiHatasi(502, govde);
    expect([h.kod, h.bankaKodu, h.izNo, h.ayrinti]).toEqual(["bank_error", "TR.OHVPS.Server.InternalError", "00-abc-01", "Zaman aşımı"]);
    expect(dogrulamaHatasiMi(govde)).toBe(false);
    expect(problemMi({ title: "x" })).toBe(false);
  });

  it("code'suz ProblemDetails, düz metin, boş gövde", async () => {
    expect(apiHatasi(401, { title: "Unauthorized", status: 401 }).kod).toBeNull();
    expect((await yanittanHata(new Response("Bulunamadı", { status: 404 }))).baslik).toBe("Bulunamadı");
    // Kodsuz 5xx: sunucunun (İngilizce) başlığı yerine genel metin (W9).
    expect((await yanittanHata(new Response("Service Unavailable", { status: 503 }))).baslik).toMatch(/ters gitti/);
    expect(apiHatasi(500, { title: "An error occurred while processing your request.", status: 500 }).baslik).toMatch(/ters gitti/);
    expect((await yanittanHata(new Response(null, { status: 500 }))).baslik).toMatch(/ters gitti/);
  });
});
