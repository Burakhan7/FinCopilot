"use client";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { bankaHataEylemi } from "@/lib/banka";
import { tcknKaydet } from "@/lib/bankaIstemcisi";
import { hataEylemi, kimlikIste } from "@/lib/kimlikIstemcisi";
import { pinHatasi, tcknHatasi } from "@/lib/kimlikKurallari";
import { Alan } from "../Alan";
import { Dugme, DugmeBag } from "../Dugme";
import { GirisMesaji } from "../Giris/GirisCercevesi";
import g from "../Giris/Giris.module.css";
import { PinKutusu } from "../Giris/PinKutusu";

const YOL = "/banka/kimlik-duzelt";

/** 1. adım: oturumdaki numaraya SMS kodu (numara BFF'de /me'den; istemci göndermez). */
export function KodIste() {
  const router = useRouter();
  const [bekliyor, setBekliyor] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  async function iste() {
    setBekliyor(true);
    setHata(null);
    const r = await kimlikIste<{ sonraki: string }>("otp", { amac: "tckn" });
    if (r.tamam) {
      router.replace(r.veri.sonraki);
      return;
    }
    setBekliyor(false);
    const e = hataEylemi(r.hata, "telefon", YOL);
    if (e.tur === "git") router.replace(e.yol);
    else if ("metin" in e && e.metin) setHata(e.metin);
  }
  return (
    <div className={g.form}>
      {hata && <GirisMesaji tur="hata">{hata}</GirisMesaji>}
      <div className={g.eylem}>
        <Dugme genis onClick={() => void iste()} yukleniyor={bekliyor}>
          SMS kodu gönder
        </Dugme>
      </div>
    </div>
  );
}

/**
 * 2. adım (SMS doğrulandı): yeni numara + PIN → PUT /api/me/tckn (bileti BFF ekler). Bağlı banka varken değiştirilemez
 * (tckn_change_blocked: mesaj + Hesap'ta bağlı bankalara bağlantı, orada kaldırılır; S23).
 */
export function YeniKimlikFormu() {
  const router = useRouter();
  const [tckn, setTckn] = useState("");
  const [pin, setPin] = useState("");
  const [hatalar, setHatalar] = useState<{ tckn?: string | null; pin?: string | null }>({});
  const [hata, setHata] = useState<string | null>(null);
  const [kilitli, setKilitli] = useState(false);
  const [bitti, setBitti] = useState(false);
  const [bekliyor, setBekliyor] = useState(false);
  const [engel, setEngel] = useState(false);

  async function gonder() {
    const h = { tckn: tcknHatasi(tckn), pin: pin.length === 6 && /^\d+$/.test(pin) ? null : pinHatasi(pin) ?? "PIN 6 haneli rakam olmalı." };
    setHatalar(h);
    setHata(null);
    if (h.tckn || h.pin) return;
    setBekliyor(true);
    const r = await tcknKaydet(tckn, pin);
    setBekliyor(false);
    setPin("");
    if (r.tamam) {
      setTckn("");
      setBitti(true);
      return;
    }
    const k = r.hata.kod;
    if (k === "flow_expired" || k === "verification_invalid" || k === "verification_required" || k === "tckn_already_set") {
      router.replace(`${YOL}?neden=bilet`);
      return;
    }
    if (k === "account_locked") setKilitli(true);
    setEngel(k === "tckn_change_blocked");
    const e = bankaHataEylemi(r.hata);
    if (e.tur === "oturum") return;
    if (k === "validation") setHatalar({ tckn: r.hata.baslik });
    else if (k === "invalid_pin") setHatalar({ pin: r.hata.baslik });
    else setHata("metin" in e && e.metin ? e.metin : r.hata.baslik);
  }

  if (bitti)
    return (
      <div className={g.form}>
        <GirisMesaji tur="bilgi">Kimlik numaran güncellendi. Bekleyen bağlantılar kapatıldı; bankanı yeniden bağlayabilirsin.</GirisMesaji>
        <div className={g.eylem}>
          <DugmeBag href="/banka" genis>
            Bankanı bağla
          </DugmeBag>
        </div>
      </div>
    );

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
      <Alan
        etiket="Yeni T.C. kimlik no"
        inputMode="numeric"
        maxLength={11}
        autoComplete="off"
        spellCheck={false}
        value={tckn}
        onChange={(e) => setTckn(e.target.value.replace(/\D/g, "").slice(0, 11))}
        hata={hatalar.tckn}
      />
      <div style={{ marginTop: 16 }}>
        <PinKutusu etiket="PIN" deger={pin} degis={setPin} hata={hatalar.pin} />
      </div>
      {hata && (
        <GirisMesaji tur="hata">
          {hata}
          {engel && (
            <>
              {" "}
              <Link href="/hesap#bagli-bankalar" className={g.bag}>
                Bağlı bankalarına git
              </Link>
            </>
          )}
        </GirisMesaji>
      )}
      <div className={g.eylem}>
        <Dugme type="submit" genis yukleniyor={bekliyor} disabled={kilitli}>
          Numarayı güncelle
        </Dugme>
      </div>
    </form>
  );
}
