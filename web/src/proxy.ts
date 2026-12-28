import { type NextRequest, NextResponse } from "next/server";
import { ayarlar } from "@/bff/ayarlar";
import { DONUS_YOLU, GKD_OMRU_SN, donusuYakala } from "@/bff/banka";
import { CEREZ, cerezSil, cerezYaz } from "@/bff/cerezler";
import { kapiKarari, oturumHali } from "@/bff/kapi";
import { kaydet } from "@/bff/log";

/**
 * Sayfa kapısı (Next 16 proxy, Node çalışma ortamı). Yalnız çerezlere bakar: token yenilemez, backend'e gitmez.
 *  - (uygulama) sayfaları: oturum yok → /giris?donus=…, kilitli → /kilit?donus=…
 *  - giriş ekranları: oturum açıksa dönüş sayfasına (ya da /), kilitliyse /kilit
 *  - /kilit: oturum yoksa /giris, açıksa dönüş sayfasına
 *  - /pin-sifirla: her durumda açık
 * Bütün sayfa yanıtları no-store: geri tuşu ya da önbellek eski finans verisini göstermesin. (uygulama) yerleşimi aynı
 * kararı sunucuda yeniden verir (proxy tek savunma değil).
 */
export function proxy(istek: NextRequest) {
  const a = ayarlar();
  const yol = istek.nextUrl.pathname;
  // Bankadan dönüş: parametreler kilit/oturum denetiminden önce şifreli çereze, sonra parametresiz adrese (303).
  // Kilitliyse ya da oturum yoksa parametresiz adres kapıdan /kilit ya da /giris'e gider; PIN/girişten sonra sürer.
  if (yol === DONUS_YOLU && istek.nextUrl.search) return donusYonlendir(istek, a);
  const { hal, olu } = oturumHali(istek.cookies, a);
  const hedef = kapiKarari(yol, hal, istek.nextUrl.searchParams.get("donus"));

  let yanit: NextResponse;
  if (hedef) {
    const url = istek.nextUrl.clone();
    const [p, q] = hedef.split("?");
    url.pathname = p!;
    url.search = q ? `?${q}` : "";
    yanit = NextResponse.redirect(url, 307);
  } else {
    const basliklar = new Headers(istek.headers);
    basliklar.set(YOL_BASLIGI, yol);
    yanit = NextResponse.next({ request: { headers: basliklar } });
  }
  yanit.headers.set("Cache-Control", "private, no-store, max-age=0");
  // Ölü zincirin çerezleri (çıkış yanıtı kaybolmuş): tarayıcıdan da silinir.
  if (olu)
    for (const ad of [CEREZ.erisim, CEREZ.yenileme, CEREZ.etkin, CEREZ.ad]) yanit.headers.append("set-cookie", cerezSil(ad, a.guvenli));
  return yanit;
}

function donusYonlendir(istek: NextRequest, a: ReturnType<typeof ayarlar>) {
  const y = donusuYakala(istek.nextUrl, istek.cookies, a);
  const url = istek.nextUrl.clone();
  url.search = "";
  const yanit = NextResponse.redirect(url, 303);
  if (y.cerez) yanit.headers.append("set-cookie", cerezYaz(CEREZ.gkd, y.cerez, { guvenli: a.guvenli, omurSn: GKD_OMRU_SN }));
  else kaydet("info", "gkd_donusu_yazilmadi", { neden: y.sonuc });
  yanit.headers.set("Cache-Control", "private, no-store, max-age=0");
  yanit.headers.set("Referrer-Policy", "no-referrer");
  return yanit;
}

/** Yerleşim dönüş adresini buradan okur (sunucu bileşeni yolu bilmez). İstemciden gelen aynı adlı başlık ezilir. */
const YOL_BASLIGI = "x-fc-yol";

export const config = {
  // /api (BFF kendi denetler), Next'in iç dosyaları ve uzantılı statik dosyalar hariç.
  matcher: ["/((?!api(?:/|$)|_next/|favicon\\.ico$|.*\\.[A-Za-z0-9]+$).*)"],
};
