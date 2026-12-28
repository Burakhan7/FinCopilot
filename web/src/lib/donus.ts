/**
 * Girişten/kilitten sonra dönülecek sayfa. Yalnız kendi sitemizdeki bir uygulama yolu olabilir: tekrar tekrar çözülür
 * (çift kodlanmış %252F dahil), sonra yalnız "/harf-rakam/…" desenine uyan yol kabul edilir. "//site", "/\site",
 * "https://", sorgu, parça, nokta bölümü ve giriş/kilit yolları reddedilir.
 */
const DESEN = /^\/[a-z0-9-]+(?:\/[a-z0-9-]+)*$|^\/$/;
const OTURUMSUZ = /^\/(?:giris|kilit|pin-sifirla|api|_next)(?:\/|$)/;

export function guvenliDonus(ham: string | null | undefined): string | null {
  if (!ham || ham.length > 200) return null;
  let s = ham;
  for (let i = 0; i < 4; i++) {
    let c: string;
    try {
      c = decodeURIComponent(s);
    } catch {
      return null;
    }
    if (c === s) break;
    s = c;
    if (i === 3) return null; // hâlâ kodlu: reddet
  }
  if (!DESEN.test(s) || OTURUMSUZ.test(s)) return null;
  return s;
}

/** `/giris?donus=…` biçiminde; geçersizse dönüşsüz. */
export function donuslu(yol: string, donus: string | null | undefined): string {
  const d = guvenliDonus(donus);
  return d && d !== "/" ? `${yol}?donus=${encodeURIComponent(d)}` : yol;
}
