"use client";
import { useRouter } from "next/navigation";
import { useCallback, useRef, useState } from "react";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { Dugme } from "../Dugme";
import { GirisMesaji } from "./GirisCercevesi";
import s from "./Giris.module.css";
import { KodGirisi } from "./KodGirisi";
import { dakikaSaniye, useGeriSayim } from "./geriSayim";

/**
 * SMS kodu adımı: kod 3 dakika geçerli (sunucunun expiresAt'inden kalan süre), yeni kod 60 sn sonra. Kod yapıştırılabilir,
 * 6. hanede bir kez gönderilir.
 */
export function KodFormu({
  amac,
  kodKalanMs,
  yenidenMs,
}: {
  amac: "giris" | "sifirla" | "tckn";
  kodKalanMs: number;
  yenidenMs: number;
}) {
  const router = useRouter();
  const telefonYolu = amac === "sifirla" ? "/pin-sifirla" : amac === "tckn" ? "/banka/kimlik-duzelt" : "/giris/telefon";
  const [kod, setKod] = useState("");
  const [sureler, setSureler] = useState({ kod: kodKalanMs, yeniden: yenidenMs, tur: 0 });
  const kodKalan = useGeriSayim(sureler.kod, sureler.tur);
  const yenidenKalan = useGeriSayim(sureler.yeniden, sureler.tur);
  const [hata, setHata] = useState<string | null>(null);
  const [bilgi, setBilgi] = useState<string | null>(null);
  const [tekrar, setTekrar] = useState(false);
  const [sinir, setSinir] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);
  const ucusta = useRef(false);
  const doldu = kodKalan <= 0;

  const dogrula = useCallback(
    async (deger: string) => {
      if (ucusta.current || deger.length !== 6) return;
      ucusta.current = true;
      setBekliyor(true);
      setHata(null);
      setBilgi(null);
      const r = await kimlikIste<{ sonraki: string }>("otp/verify", { code: deger });
      if (r.tamam) {
        router.replace(r.veri.sonraki);
        return;
      }
      ucusta.current = false;
      setBekliyor(false);
      const e = hataEylemi(r.hata, "kod", telefonYolu);
      setTekrar(e.tur === "tekrar");
      if (e.tur === "git") router.replace(e.yol);
      else if (e.tur === "mesaj" || e.tur === "tekrar" || e.tur === "kod-siniri") {
        setHata(e.metin);
        if (e.tur === "mesaj" && e.kodTemizle) setKod("");
      }
    },
    [router, telefonYolu],
  );

  async function yenidenGonder() {
    if (bekliyor || yenidenKalan > 0 || sinir) return;
    setBekliyor(true);
    setHata(null);
    const r = await kimlikIste<{ kodKalanMs: number; yenidenMs: number }>("otp");
    setBekliyor(false);
    if (r.tamam) {
      setKod("");
      setSureler((x) => ({ kod: r.veri.kodKalanMs, yeniden: r.veri.yenidenMs, tur: x.tur + 1 }));
      setBilgi("Yeni kodu gönderdik.");
      return;
    }
    const e = hataEylemi(r.hata, "kod", telefonYolu);
    if (e.tur === "git") router.replace(e.yol);
    else if (e.tur === "kod-siniri") {
      setSinir(true);
      setHata(e.metin);
    } else if ("metin" in e && e.metin) setHata(e.metin);
  }

  return (
    <form
      className={s.form}
      onSubmit={(e) => {
        e.preventDefault();
        void dogrula(kod);
      }}
      noValidate
    >
      <KodGirisi
        deger={kod}
        degis={(v) => {
          setKod(v);
          if (tekrar) setTekrar(false);
          // 6. hanede (yazarak, yapıştırarak ya da SMS'ten doldurarak) bir kez gönderilir.
          if (v.length === 6 && kod.length !== 6 && !doldu) void dogrula(v);
        }}
        hata={hata}
        kapali={bekliyor && !tekrar}
      />
      <p className={s.kucukMetin} aria-live="off">
        {doldu ? "Kodun süresi doldu. Yeni kod iste." : `Kod ${dakikaSaniye(kodKalan)} içinde geçerli.`}
      </p>
      {hata && <GirisMesaji tur="hata">{hata}</GirisMesaji>}
      {bilgi && !hata && <GirisMesaji tur="bilgi">{bilgi}</GirisMesaji>}
      <div className={s.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor} disabled={kod.length !== 6 || doldu}>
          {tekrar ? "Tekrar dene" : "Doğrula"}
        </Dugme>
        <div className={s.ortala}>
          {sinir ? null : yenidenKalan > 0 ? (
            <p className={s.kucukMetin}>{`Yeni kod için ${dakikaSaniye(yenidenKalan)} bekle.`}</p>
          ) : (
            <button type="button" className={s.bagDugme} onClick={() => void yenidenGonder()} disabled={bekliyor}>
              Kodu yeniden gönder
            </button>
          )}
        </div>
      </div>
    </form>
  );
}
