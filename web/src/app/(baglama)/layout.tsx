import { cookies, headers } from "next/headers";
import { redirect } from "next/navigation";
import { OturumKapisi } from "@/components/Kabuk/OturumKapisi";
import { ayarlar } from "@/bff/ayarlar";
import { kapiKarari, kilideKalan, oturumHali } from "@/bff/kapi";

/**
 * Banka bağlama ekranları (W2): oturum açık, üst menü yok (giriş ekranları gibi tek sütun). Kapı (uygulama) ile aynı:
 * proxy + burada sunucuda yeniden denetim; kilit ve çoklu sekme OturumKapisi'nda.
 */
export default async function BaglamaYerlesimi({ children }: { children: React.ReactNode }) {
  const a = ayarlar();
  const c = await cookies();
  const { hal } = oturumHali(c, a);
  if (hal !== "acik") {
    const yol = (await headers()).get("x-fc-yol") ?? "/banka";
    redirect(kapiKarari(yol, hal, null) ?? "/giris");
  }
  return (
    <OturumKapisi kalanMs={kilideKalan(c, a)} kilitMs={a.kilitMs}>
      {children}
    </OturumKapisi>
  );
}
