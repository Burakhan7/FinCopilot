"use client";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { adHatasi, pinHatasi } from "@/lib/kimlikKurallari";
import { oturumAcildi } from "@/lib/oturumOlaylari";
import { Alan } from "../Alan";
import { Dugme } from "../Dugme";
import { GirisMesaji } from "./GirisCercevesi";
import s from "./Giris.module.css";
import { PinKutusu } from "./PinKutusu";

type Alanlar = { ad?: string | null; pin?: string | null; tekrar?: string | null };

/** Kayıt: ad (zorunlu, en az 2 karakter) + PIN iki kez. Kolay PIN kuralı backend'le aynı. */
export function KayitFormu({ telefonYolu }: { telefonYolu: string }) {
  const router = useRouter();
  const [ad, setAd] = useState("");
  const [pin, setPin] = useState("");
  const [pin2, setPin2] = useState("");
  const [alan, setAlan] = useState<Alanlar>({});
  const [mesaj, setMesaj] = useState<string | null>(null);
  const [tekrar, setTekrar] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);

  async function gonder(e: React.FormEvent) {
    e.preventDefault();
    if (bekliyor) return;
    const h: Alanlar = {
      ad: adHatasi(ad),
      pin: pinHatasi(pin),
      tekrar: pin2 && pin2 !== pin ? "PIN'ler aynı değil." : !pin2 ? "PIN'i tekrar gir." : null,
    };
    setAlan(h);
    setMesaj(null);
    if (h.ad || h.pin || h.tekrar) return;
    setBekliyor(true);
    const r = await kimlikIste<{ hedef: string }>("register", { fullName: ad.trim(), pin });
    if (r.tamam) {
      oturumAcildi(r.veri.hedef);
      return;
    }
    setBekliyor(false);
    const x = hataEylemi(r.hata, "kayit", telefonYolu);
    setTekrar(x.tur === "tekrar");
    if (x.tur === "git") router.replace(x.yol);
    else if (x.tur === "mesaj" && (x.alan === "pin" || x.alan === "ad")) {
      setAlan({ [x.alan]: x.metin });
      if (x.alan === "pin") {
        setPin("");
        setPin2("");
      }
    } else if ("metin" in x && x.metin) setMesaj(x.metin);
  }

  return (
    <form className={s.form} onSubmit={gonder} noValidate autoComplete="off">
      <Alan
        etiket="Adın"
        autoComplete="given-name"
        autoFocus
        value={ad}
        onChange={(e) => setAd(e.target.value)}
        maxLength={200}
        hata={alan.ad}
      />
      <PinKutusu
        etiket="PIN"
        deger={pin}
        degis={setPin}
        yardim="123456 ya da 111111 gibi tahmin edilebilir PIN kabul edilmez."
        hata={alan.pin}
      />
      <PinKutusu etiket="PIN tekrar" deger={pin2} degis={setPin2} hata={alan.tekrar} />
      {mesaj && <GirisMesaji tur="hata">{mesaj}</GirisMesaji>}
      <div className={s.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor}>
          {tekrar ? "Tekrar dene" : "Devam et"}
        </Dugme>
      </div>
    </form>
  );
}
