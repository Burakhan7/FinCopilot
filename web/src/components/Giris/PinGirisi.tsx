"use client";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useState } from "react";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { kilitle, oturumAcildi, oturumBitti } from "@/lib/oturumOlaylari";
import { GirisMesaji } from "./GirisCercevesi";
import s from "./Giris.module.css";
import { type PinSonucu, PinTuslari } from "./PinTuslari";

/**
 * PIN ile giriş (login) ve kilit açma (unlock) ortak gövdesi: tuş takımı, hata metni, hesap kilidi, sıfırlama bağlantısı.
 */
export function PinGovdesi({
  islem,
  donus,
  telefonYolu,
  ekBaglanti,
}: {
  islem: "login" | "unlock";
  donus: string | null;
  telefonYolu: string;
  ekBaglanti?: React.ReactNode;
}) {
  const router = useRouter();
  const [mesaj, setMesaj] = useState<string | null>(null);
  const [hesapKilitli, setHesapKilitli] = useState(false);
  const [tekrar, setTekrar] = useState(false);
  const [gidiyor, setGidiyor] = useState(false);

  const gonder = useCallback(
    async (pin: string): Promise<PinSonucu> => {
      setMesaj(null);
      setTekrar(false);
      const r = await kimlikIste<{ hedef: string }>(islem, islem === "unlock" ? { pin, donus } : { pin });
      if (r.tamam) {
        setGidiyor(true);
        oturumAcildi(r.veri.hedef);
        return "koru";
      }
      const e = hataEylemi(r.hata, islem === "unlock" ? "kilit" : "pin", telefonYolu);
      switch (e.tur) {
        case "tekrar":
          setTekrar(true);
          setMesaj(e.metin);
          return "koru";
        case "hesap-kilitli":
          setHesapKilitli(true);
          setMesaj(e.metin);
          return "temizle";
        case "git":
          setGidiyor(true);
          router.replace(e.yol);
          return "koru";
        case "oturum-bitti":
          setGidiyor(true);
          void oturumBitti();
          return "koru";
        case "kilitli":
          kilitle();
          return "temizle";
        default:
          setMesaj(e.metin);
          return e.tur === "mesaj" && e.pinTemizle === false ? "koru" : "temizle";
      }
    },
    [islem, donus, telefonYolu, router],
  );

  return (
    <>
      <PinTuslari gonder={gonder} kapali={hesapKilitli || gidiyor} tekrarGoster={tekrar} />
      {mesaj && <GirisMesaji tur="hata">{mesaj}</GirisMesaji>}
      {!hesapKilitli && <p className={[s.kucukMetin, s.ortala].join(" ")}>5 yanlış denemede 15 dakika beklemen gerekir.</p>}
      <div className={[s.eylem, s.ortala].join(" ")}>
        <Link href="/pin-sifirla" className={s.bag}>
          PIN&apos;imi unuttum, SMS ile sıfırla
        </Link>
        {ekBaglanti}
      </div>
    </>
  );
}
