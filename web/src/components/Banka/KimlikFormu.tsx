"use client";
import { useQuery } from "@tanstack/react-query";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { bankaHataEylemi } from "@/lib/banka";
import { oku, tcknKaydet } from "@/lib/bankaIstemcisi";
import { tcknHatasi } from "@/lib/kimlikKurallari";
import { Alan } from "../Alan";
import { Dugme } from "../Dugme";
import { GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { useBaslat } from "./useBaslat";

/**
 * T.C. kimlik no: istemcide backend'in kuralıyla denetlenir (Tckn.IsValid), kaydedilir (PUT /me/tckn), bağlantı
 * başlar. Numara yalnız bileşen durumunda ve istek gövdesinde; adrese, depoya, çereze yazılmaz.
 */
export function KimlikFormu({ hhsKod }: { hhsKod: string }) {
  const router = useRouter();
  const bankalar = useQuery({ queryKey: ["banks"], queryFn: () => oku("/banks") });
  const banka = bankalar.data?.find((b) => b.hhsKod === hhsKod);
  const [tckn, setTckn] = useState("");
  const [alanHatasi, setAlanHatasi] = useState<string | null>(null);
  const [hata, setHata] = useState<string | null>(null);
  const [bekliyor, setBekliyor] = useState(false);
  const { baslat, hata: baslatHatasi, ucusta } = useBaslat();

  if (!hhsKod)
    return (
      <>
        <GirisMesaji tur="bilgi">Önce bağlanacak bankayı seç.</GirisMesaji>
        <div className={g.eylem}>
          <Link href="/banka" className={g.bag}>
            Bankalara dön
          </Link>
        </div>
      </>
    );

  async function gonder() {
    const h = tcknHatasi(tckn);
    setAlanHatasi(h);
    setHata(null);
    if (h) return;
    setBekliyor(true);
    const r = await tcknKaydet(tckn);
    // Zaten kayıtlıysa (başka sekmeden) bağlantıya devam.
    if (r.tamam || r.hata.kod === "tckn_already_set") {
      setTckn("");
      await baslat(hhsKod);
      setBekliyor(false);
      return;
    }
    setBekliyor(false);
    const e = bankaHataEylemi(r.hata);
    if (e.tur === "oturum") return;
    if (r.hata.kod === "validation") setAlanHatasi(r.hata.baslik);
    else setHata("metin" in e && e.metin ? e.metin : r.hata.baslik);
    if (e.tur === "kimlik") router.refresh();
  }

  const mesaj = hata ?? (baslatHatasi && "metin" in baslatHatasi ? baslatHatasi.metin : null);
  return (
    <form
      className={g.form}
      onSubmit={(e) => {
        e.preventDefault();
        void gonder();
      }}
      noValidate
      autoComplete="off"
    >
      <p className={g.alt} style={{ marginTop: 0 }}>
        {banka ? `${banka.name} seni bu numarayla tanıyor.` : "Banka seni bu numarayla tanıyor."} Bir kez soruyoruz ve şifreli
        saklıyoruz.
      </p>
      <div style={{ marginTop: 24 }}>
        <Alan
          etiket="T.C. kimlik no"
          inputMode="numeric"
          maxLength={11}
          autoComplete="off"
          spellCheck={false}
          value={tckn}
          onChange={(e) => {
            setTckn(e.target.value.replace(/\D/g, "").slice(0, 11));
            setAlanHatasi(null);
          }}
          yardim="11 hane. Yalnız bankaya izin isteği için kullanılır."
          hata={alanHatasi}
        />
      </div>
      {mesaj && <GirisMesaji tur="hata">{mesaj}</GirisMesaji>}
      <div className={g.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor || ucusta !== null}>
          Bankada onaya git
        </Dugme>
      </div>
    </form>
  );
}
