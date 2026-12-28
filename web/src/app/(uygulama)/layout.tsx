import { cookies, headers } from "next/headers";
import { redirect } from "next/navigation";
import { Kabuk } from "@/components/Kabuk/Kabuk";
import { OturumKapisi } from "@/components/Kabuk/OturumKapisi";
import { ayarlar } from "@/bff/ayarlar";
import { kapiKarari, kilideKalan, oturumHali } from "@/bff/kapi";

/**
 * Oturum açık sayfalar. Sayfa kapısı proxy'de; burada sunucuda yeniden denetlenir (proxy tek savunma değil): oturum
 * yoksa /giris, kilitliyse /kilit; sayfa hiçbir an görünmez. Kilide kalan süre istemci zamanlayıcısına gider.
 */
export default async function UygulamaYerlesimi({ children }: { children: React.ReactNode }) {
  const a = ayarlar();
  const c = await cookies();
  const { hal } = oturumHali(c, a);
  if (hal !== "acik") {
    const yol = (await headers()).get("x-fc-yol") ?? "/";
    redirect(kapiKarari(yol, hal, null) ?? "/giris");
  }
  return (
    <OturumKapisi kalanMs={kilideKalan(c, a)} kilitMs={a.kilitMs}>
      <Kabuk>{children}</Kabuk>
    </OturumKapisi>
  );
}
