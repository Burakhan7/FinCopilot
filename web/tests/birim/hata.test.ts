import { describe, expect, it } from "vitest";
import { apiHatasi, apiHatasiMi, yanittanHata } from "@/lib/hata";

describe("ApiHatasi", () => {
  it("ProblemDetails + code", () => {
    const h = apiHatasi(401, { status: 401, title: "PIN hatalı. 4 deneme hakkın kaldı.", code: "invalid_pin" });
    expect(h).toEqual({ durum: 401, kod: "invalid_pin", baslik: "PIN hatalı. 4 deneme hakkın kaldı.", ayrinti: null, alanlar: {} });
    expect(apiHatasiMi(h)).toBe(true);
  });

  it("doğrulama hatası: ilk alan mesajı başlık olur", () => {
    const h = apiHatasi(400, { title: "Doğrulama hatası", status: 400, errors: { Tckn: ["T.C. kimlik no 11 haneli olmalı."], Pin: ["Zorunlu"] } });
    expect(h.kod).toBe("validation");
    expect(h.baslik).toBe("T.C. kimlik no 11 haneli olmalı.");
    expect(h.alanlar.Pin).toEqual(["Zorunlu"]);
  });

  it("code'suz ProblemDetails, düz metin, boş gövde", async () => {
    expect(apiHatasi(401, { title: "Unauthorized", status: 401 }).kod).toBeNull();
    expect((await yanittanHata(new Response("Service Unavailable", { status: 503 }))).baslik).toBe("Service Unavailable");
    expect((await yanittanHata(new Response(null, { status: 500 }))).baslik).toMatch(/ters gitti/);
  });
});
