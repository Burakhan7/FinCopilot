import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { telefonuMaskele } from "@/lib/kimlikKurallari";
import { ADIM_YOLU, type Adim, type Akis, type AkisAmaci, YENIDEN_GONDERME_MS, adim, akisCoz, girisAkisi } from "./akis";
import { ayarlar } from "./ayarlar";
import { CEREZ } from "./cerezler";
import { type OturumHali, oturumHali } from "./kapi";

/** Sayfaya giden akış bilgisi: numara yalnız maskeli; kalan süreler ms (istemci saatinden bağımsız sayar). */
export interface AkisGorunumu {
  amac: AkisAmaci;
  telefonMaskeli: string;
  kodKalanMs: number;
  yenidenMs: number;
  kayitli: boolean | null;
}

export async function akisOku(): Promise<{ akis: Akis | null; adim: Adim; neden: string | null; hal: OturumHali }> {
  const c = await cookies();
  const a = ayarlar();
  // Kimlik düzeltme akışı (oturum açıkken) giriş ekranlarında yok sayılır: oturumsuz adıma yönlendirme döngüsü olmasın.
  const akis = girisAkisi(akisCoz(c.get(CEREZ.akis)?.value, a.anahtar.akis));
  const d = adim(akis, Boolean(c.get(CEREZ.bilet)?.value), Date.now());
  return { akis, adim: d.adim, neden: d.neden, hal: oturumHali(c, a).hal };
}

/**
 * Adım sayfası (kod, kayıt, PIN, yeni PIN): akış bu adımda değilse doğru adıma yönlendirir. Sayfa yenilenince akış
 * kaldığı yerden sürer; kodun ya da biletin süresi dolduysa telefon adımına neden ile döner.
 */
export async function adimSayfasi(yol: string, varsayilanAmac: AkisAmaci): Promise<AkisGorunumu> {
  const d = await akisOku();
  const amac = d.akis?.amac ?? varsayilanAmac;
  const hedef = ADIM_YOLU[amac][d.adim];
  if (hedef !== yol || !d.akis) redirect(d.neden ? `${hedef}?neden=${d.neden}` : hedef);
  const simdi = Date.now();
  return {
    amac,
    telefonMaskeli: telefonuMaskele(d.akis.telefon),
    kodKalanMs: Math.max(0, d.akis.kodBitis - simdi),
    yenidenMs: Math.max(0, d.akis.gonderim + YENIDEN_GONDERME_MS - simdi),
    kayitli: d.akis.dogrulama?.kayitli ?? null,
  };
}

/** Telefon adımı: yeni akış başlatır; "Numarayı değiştir"de numara akıştan doldurulur (yalnız sayfa HTML'inde). */
export async function telefonSayfasi(): Promise<{ telefon: string; hal: OturumHali }> {
  const d = await akisOku();
  const t = d.akis?.telefon.replace(/^\+90/, "") ?? "";
  return { telefon: t.length === 10 ? `0${t.slice(0, 3)} ${t.slice(3, 6)} ${t.slice(6, 8)} ${t.slice(8)}` : "", hal: d.hal };
}

/** Kimlik numarası düzeltme sayfası: adım şifreli akış çerezinden (yalnız amacı "tckn" olan akış). */
export async function kimlikDuzeltAdimi(): Promise<{
  adim: "telefon" | "kod" | "numara";
  neden: string | null;
  telefonMaskeli: string;
  kodKalanMs: number;
  yenidenMs: number;
}> {
  const c = await cookies();
  const a = ayarlar();
  const ham = akisCoz(c.get(CEREZ.akis)?.value, a.anahtar.akis);
  const akis = ham?.amac === "tckn" ? ham : null;
  const simdi = Date.now();
  const d = adim(akis, Boolean(c.get(CEREZ.bilet)?.value), simdi);
  return {
    adim: !akis || d.adim === "telefon" ? "telefon" : d.adim === "kod" ? "kod" : "numara",
    neden: d.neden,
    telefonMaskeli: akis ? telefonuMaskele(akis.telefon) : "",
    kodKalanMs: akis ? Math.max(0, akis.kodBitis - simdi) : 0,
    yenidenMs: akis ? Math.max(0, akis.gonderim + YENIDEN_GONDERME_MS - simdi) : 0,
  };
}
