"use client";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { telefonuNormallestir } from "@/lib/kimlikKurallari";
import { Alan } from "../Alan";
import { Dugme } from "../Dugme";
import { GirisMesaji } from "./GirisCercevesi";
import s from "./Giris.module.css";

/** Telefon adımı (giriş ve PIN sıfırlama). Numara yalnız istek gövdesinde gider; adres çubuğuna yazılmaz. */
export function TelefonFormu({
  amac,
  ilkDeger,
  donus,
  dugmeMetni = "Kod gönder",
}: {
  amac: "giris" | "sifirla";
  ilkDeger: string;
  donus: string | null;
  dugmeMetni?: string;
}) {
  const router = useRouter();
  const [telefon, setTelefon] = useState(ilkDeger);
  const [alanHatasi, setAlanHatasi] = useState<string | null>(null);
  const [mesaj, setMesaj] = useState<string | null>(null);
  const [tekrar, setTekrar] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);

  async function gonder(e: React.FormEvent) {
    e.preventDefault();
    if (bekliyor) return;
    setMesaj(null);
    if (!telefonuNormallestir(telefon)) {
      setAlanHatasi("Geçerli bir cep telefonu numarası girin (5XX XXX XX XX).");
      return;
    }
    setAlanHatasi(null);
    setBekliyor(true);
    const r = await kimlikIste<{ sonraki: string }>("otp", { phone: telefon, amac, donus });
    if (r.tamam) {
      router.replace(r.veri.sonraki);
      return;
    }
    setBekliyor(false);
    const e2 = hataEylemi(r.hata, "telefon", amac === "sifirla" ? "/pin-sifirla" : "/giris/telefon");
    setTekrar(e2.tur === "tekrar");
    if (e2.tur === "mesaj" && e2.alan === "telefon") setAlanHatasi(e2.metin);
    else if (e2.tur === "git") router.replace(e2.yol);
    else if ("metin" in e2 && e2.metin) setMesaj(e2.metin);
  }

  return (
    <form className={s.form} onSubmit={gonder} noValidate>
      <Alan
        etiket="Cep telefonu"
        type="tel"
        inputMode="tel"
        autoComplete="tel-national"
        placeholder="05XX XXX XX XX"
        autoFocus
        value={telefon}
        onChange={(e) => setTelefon(e.target.value)}
        yardim="Numaran yalnız giriş için kullanılır; reklam ya da arama için değil."
        hata={alanHatasi}
      />
      {mesaj && <GirisMesaji tur="hata">{mesaj}</GirisMesaji>}
      <div className={s.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor}>
          {tekrar ? "Tekrar dene" : dugmeMetni}
        </Dugme>
      </div>
    </form>
  );
}
