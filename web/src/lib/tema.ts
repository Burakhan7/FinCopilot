/** Tema: sistem tercihi esas; elle seçim çerezde (sunucu ilk HTML'e yazar, açılışta renk sıçraması olmaz). */
export const TEMA_CEREZI = "fc_tema";
export type Tema = "sistem" | "acik" | "koyu";

export function temaOku(deger: string | undefined | null): Tema {
  return deger === "acik" || deger === "koyu" ? deger : "sistem";
}

/** <html data-theme>: sistemde öznitelik yok. */
export function temaOzniteligi(t: Tema): "acik" | "koyu" | undefined {
  return t === "sistem" ? undefined : t;
}

/** Tarayıcıda uygular ve çereze yazar (gizli değil; sunucu ilk HTML'e yazsın diye, 1 yıl). */
export function temaUygula(t: Tema) {
  const o = temaOzniteligi(t);
  const kok = document.documentElement;
  if (o) kok.dataset.theme = o;
  else delete kok.dataset.theme;
  document.cookie = `${TEMA_CEREZI}=${t}; Path=/; Max-Age=31536000; SameSite=Lax`;
}
