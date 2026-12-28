/**
 * Backend'deki giriş kurallarının istemci kopyası (api/src/FinCopilot.Application/Auth: PhoneNumber,
 * AuthValidationRules). Son söz backend'in; burada yalnız kullanıcıya erken söylemek için. Eşlik testi backend'in
 * birim test örneklerini okur (tests/birim/kimlikKurallari.test.ts).
 */

/** PhoneNumber.TryNormalize: Türkiye cep numarası → +905XXXXXXXXX; olmazsa null. */
export function telefonuNormallestir(girdi: string | null | undefined): string | null {
  if (!girdi || !girdi.trim()) return null;
  let d = girdi.replace(/[\s\-()]/g, "");
  if (d.startsWith("+90")) d = d.slice(3);
  else if (d.startsWith("0090")) d = d.slice(4);
  else if (d.startsWith("90") && d.length === 12) d = d.slice(2);
  else if (d.startsWith("0") && d.length === 11) d = d.slice(1);
  if (d.length !== 10 || d[0] !== "5" || !/^[0-9]+$/.test(d)) return null;
  return `+90${d}`;
}

/** Ekranda: "+90 532 ••• 45 67" (ilk 3 ve son 4 hane). */
export function telefonuMaskele(e164: string): string {
  const d = e164.replace(/^\+90/, "");
  if (d.length !== 10) return "kayıtlı numaran";
  return `+90 ${d.slice(0, 3)} ••• ${d.slice(6, 8)} ${d.slice(8)}`;
}

/** AuthValidationRules.IsWeakPin: bütün haneler aynı ya da ardışık artan/azalan (111111, 123456, 654321). */
export function kolayPinMi(pin: string): boolean {
  if (pin.length < 2 || !/^[0-9]+$/.test(pin)) return false;
  let ayni = true;
  let artan = true;
  let azalan = true;
  for (let i = 1; i < pin.length; i++) {
    const fark = pin.charCodeAt(i) - pin.charCodeAt(i - 1);
    ayni &&= fark === 0;
    artan &&= fark === 1;
    azalan &&= fark === -1;
  }
  return ayni || artan || azalan;
}

export const PIN_UZUNLUGU = 6;

/** AuthValidationRules.ValidPin mesajlarıyla aynı; geçerliyse null. */
export function pinHatasi(pin: string): string | null {
  if (!pin) return "PIN gerekli.";
  if (!/^[0-9]{6}$/.test(pin)) return "PIN 6 haneli rakam olmalı.";
  if (kolayPinMi(pin)) return "PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).";
  return null;
}

/** RegisterValidator: ad en az 2, en çok 200 karakter (W1'de zorunlu). */
export function adHatasi(ad: string): string | null {
  const t = ad.trim();
  if (t.length < 2) return "Adını yaz (en az 2 karakter).";
  if (t.length > 200) return "Ad en çok 200 karakter olabilir.";
  return null;
}

/** Kilit ekranı için yalnız ilk ad (çerezde bundan fazlası durmaz). */
export function ilkAd(tamAd: string | null | undefined): string | null {
  const ilk = tamAd?.trim().split(/\s+/)[0];
  if (!ilk) return null;
  return ilk.slice(0, 40);
}
