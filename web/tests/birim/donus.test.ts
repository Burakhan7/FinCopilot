import { describe, expect, it } from "vitest";
import { donuslu, guvenliDonus } from "@/lib/donus";

describe("dönüş adresi yalnız kendi sitemizdeki yol", () => {
  it("uygulama yolları kabul edilir", () => {
    for (const y of ["/", "/hareketler", "/kartlar", "/hesap", "/plan/kmh"]) expect(guvenliDonus(y), y).toBe(y);
    expect(guvenliDonus("%2Fhareketler")).toBe("/hareketler");
  });

  it("dış site ve hileli biçimler reddedilir (kodlanmış hâlleri dahil)", () => {
    const kotu = [
      "//kotu.example",
      "/\\kotu.example",
      "\\\\kotu.example",
      "https://kotu.example",
      "http:/kotu.example",
      "javascript:alert(1)",
      "%2F%2Fkotu.example",
      "%2f%5ckotu.example",
      "%252F%252Fkotu.example",
      "%25252F%25252Fkotu.example",
      "/%2F/kotu.example",
      "/hareketler/../../kotu",
      "/hareketler?x=//kotu",
      "/hareketler#//kotu",
      "/ kotu",
      "kotu.example",
      "/giris",
      "/kilit",
      "/pin-sifirla",
      "/api/me",
      "%E0%A4%A",
      "/" + "a".repeat(300),
    ];
    for (const y of kotu) expect(guvenliDonus(y), y).toBeNull();
  });

  it("donuslu: geçersiz dönüş eklenmez", () => {
    expect(donuslu("/giris", "/kartlar")).toBe("/giris?donus=%2Fkartlar");
    expect(donuslu("/giris", "//kotu.example")).toBe("/giris");
    expect(donuslu("/giris", "/")).toBe("/giris");
  });
});
