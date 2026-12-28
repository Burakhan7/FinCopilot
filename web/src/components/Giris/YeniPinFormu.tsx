"use client";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { pinHatasi } from "@/lib/kimlikKurallari";
import { oturumAcildi } from "@/lib/oturumOlaylari";
import { Dugme } from "../Dugme";
import { Ikon } from "../Ikon";
import { GirisMesaji } from "./GirisCercevesi";
import s from "./Giris.module.css";
import { PinKutusu } from "./PinKutusu";

/** PIN sıfırlamanın son adımı: yeni PIN iki kez. Başarıda bütün cihazlardaki oturumlar kapanır, bu cihazda yeni oturum. */
export function YeniPinFormu() {
  const router = useRouter();
  const [pin, setPin] = useState("");
  const [pin2, setPin2] = useState("");
  const [alan, setAlan] = useState<{ pin?: string | null; tekrar?: string | null }>({});
  const [mesaj, setMesaj] = useState<string | null>(null);
  const [tekrar, setTekrar] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);

  async function gonder(e: React.FormEvent) {
    e.preventDefault();
    if (bekliyor) return;
    const h = { pin: pinHatasi(pin), tekrar: pin2 !== pin ? "PIN'ler aynı değil." : null };
    setAlan(h);
    setMesaj(null);
    if (h.pin || h.tekrar) return;
    setBekliyor(true);
    const r = await kimlikIste<{ hedef: string }>("pin/reset", { newPin: pin });
    if (r.tamam) {
      oturumAcildi(r.veri.hedef);
      return;
    }
    setBekliyor(false);
    const x = hataEylemi(r.hata, "yeni-pin", "/pin-sifirla");
    setTekrar(x.tur === "tekrar");
    if (x.tur === "git") router.replace(x.yol);
    else if (x.tur === "mesaj" && x.alan === "pin") {
      setAlan({ pin: x.metin });
      setPin("");
      setPin2("");
    } else if ("metin" in x && x.metin) setMesaj(x.metin);
  }

  return (
    <form className={s.form} onSubmit={gonder} noValidate autoComplete="off">
      <p className={s.guvence}>
        <Ikon ad="tamam" />
        <span>SMS kodu doğrulandı</span>
      </p>
      <PinKutusu
        etiket="Yeni PIN"
        deger={pin}
        degis={setPin}
        yardim="123456 ya da 111111 gibi tahmin edilebilir PIN kabul edilmez."
        hata={alan.pin}
        otomatikOdak
      />
      <PinKutusu etiket="Yeni PIN tekrar" deger={pin2} degis={setPin2} hata={alan.tekrar} />
      <p className={s.kucukMetin}>Bütün cihazlardaki oturumların kapanır; bu tarayıcıda yeni PIN&apos;inle devam edersin.</p>
      {mesaj && <GirisMesaji tur="hata">{mesaj}</GirisMesaji>}
      <div className={s.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor}>
          {tekrar ? "Tekrar dene" : "PIN'i değiştir"}
        </Dugme>
      </div>
    </form>
  );
}
