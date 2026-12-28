import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import { adHatasi, ilkAd, kolayPinMi, pinHatasi, telefonuMaskele, telefonuNormallestir } from "@/lib/kimlikKurallari";

/** Eşlik: backend'in birim testindeki örnekler aynen (dosya okunur, elle kopyalanmaz). */
const KAYNAK = readFileSync(
  fileURLToPath(new URL("../../../api/tests/FinCopilot.UnitTests/Auth/AuthRulesTests.cs", import.meta.url)),
  "utf8",
);

function ornekler(yontem: string): string[][] {
  const i = KAYNAK.indexOf(`public void ${yontem}`);
  const blok = KAYNAK.slice(KAYNAK.lastIndexOf("[Theory]", i), i);
  return [...blok.matchAll(/\[InlineData\(([^)]*(?:\([^)]*\)[^)]*)*)\)\]/g)].map((m) =>
    [...m[1]!.matchAll(/"([^"]*)"|\b(true|false)\b/g)].map((x) => x[1] ?? x[2]!),
  );
}

describe("backend ile aynı kurallar", () => {
  it("kolay PIN (AuthValidationRules.IsWeakPin örnekleri)", () => {
    const o = ornekler("Weak_pins_are_detected");
    expect(o.length).toBeGreaterThanOrEqual(6);
    for (const [pin, kolay] of o) expect(kolayPinMi(pin!), pin).toBe(kolay === "true");
  });

  it("telefon normalleştirme (PhoneNumber.TryNormalize örnekleri)", () => {
    const gecerli = ornekler("Turkish_mobile_numbers_normalize_to_e164");
    const gecersiz = ornekler("Invalid_numbers_are_rejected");
    expect(gecerli.length).toBeGreaterThanOrEqual(7);
    expect(gecersiz.length).toBeGreaterThanOrEqual(5);
    for (const [g] of gecerli) expect(telefonuNormallestir(g), g).toBe("+905321234567");
    for (const [g] of gecersiz) expect(telefonuNormallestir(g), g).toBeNull();
  });

  it("PIN mesajları backend ile aynı, ad zorunlu", () => {
    expect(pinHatasi("12345")).toBe("PIN 6 haneli rakam olmalı.");
    expect(pinHatasi("111111")).toMatch(/kolay/);
    expect(pinHatasi("482915")).toBeNull();
    expect(adHatasi(" A ")).not.toBeNull();
    expect(adHatasi("Ab")).toBeNull();
  });

  it("maske ve ilk ad", () => {
    expect(telefonuMaskele("+905321234567")).toBe("+90 532 ••• 45 67");
    expect(ilkAd("  Test Kullanıcı Bir ")).toBe("Test");
    expect(ilkAd("")).toBeNull();
  });
});
