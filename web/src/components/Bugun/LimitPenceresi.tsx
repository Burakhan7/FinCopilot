"use client";
import { useQuery } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { oku } from "@/lib/bankaIstemcisi";
import { tutar } from "@/lib/bicim";
import { donemCumlesi, kadarIfadesi, limitHali } from "@/lib/bugun";
import { Dugme } from "../Dugme";
import { HataHal, Iskelet } from "../Hal";
import { Pencere } from "../Pencere";
import { bugundenMi } from "./limitGecisi";
import { LIMIT } from "./sorgular";
import s from "./Bugun.module.css";

/** "Günlük limitin nasıl hesaplandı?" (/gunluk-limit): satırlar /safe-to-spend alanları, altında backend açıklaması. */
export function LimitPenceresi() {
  const router = useRouter();
  const [geri] = useState(bugundenMi);
  const limit = useQuery({ queryKey: LIMIT, queryFn: () => oku("/safe-to-spend") });
  const kapat = () => (geri ? router.back() : router.replace("/", { scroll: false }));
  const l = limit.data;

  return (
    <Pencere
      acik
      kapat={kapat}
      baslik="Günlük limitin nasıl hesaplandı?"
      eylemler={
        <Dugme genis onClick={kapat}>
          Tamam
        </Dugme>
      }
    >
      {limit.isPending ? (
        <Iskelet satir={7} etiket="Hesap yükleniyor" />
      ) : limit.isError || !l ? (
        <HataHal metin={limit.error?.baslik} tekrar={() => void limit.refetch()} />
      ) : (
        <div className={s.pencereIc}>
          <p className="ikincil">{donemCumlesi(l)}</p>
          <dl className={s.hesap}>
            <Satir ad="Gün başı nakit" deger={tutar(l.cashStartOfDay)} />
            <Satir
              ad={`${kadarIfadesi(l)} ayrılan ödemeler`}
              islec="−"
              deger={tutar(l.reserved)}
              not={l.spentToday > 0 ? "Bugün kartla harcadığın buraya değil, “Bugün harcadığın” satırına sayılıyor." : undefined}
            />
            <Satir ad="Güvenlik payı" islec="−" deger={tutar(l.safetyBuffer)} />
            <Satir ad="Gün sayısı" islec="÷" deger={`${l.days} gün`} />
            <Satir ad="Günlük limit" deger={tutar(l.dailyLimit)} vurgu />
            <Satir ad="Bugün harcadığın" deger={tutar(l.spentToday)} />
            <Satir ad="Bugün kalan" deger={tutar(l.remainingToday)} vurgu />
            {l.deficit > 0 && (
              <Satir
                ad={limitHali(l) === "acik" ? "Bütçe açığı" : "Güvenlik payından eksik"}
                deger={tutar(l.deficit)}
                risk={limitHali(l) === "acik"}
              />
            )}
          </dl>
          <p className={s.aciklama}>{l.explanation}</p>
        </div>
      )}
    </Pencere>
  );
}

function Satir({ ad, deger, islec, not, vurgu, risk }: { ad: string; deger: string; islec?: string; not?: string; vurgu?: boolean; risk?: boolean }) {
  return (
    <div className={[s.hesapSatir, vurgu && s.vurgu].filter(Boolean).join(" ")}>
      <dt>
        {islec && (
          <span className={s.islec} aria-hidden="true">
            {islec}
          </span>
        )}
        {ad}
        {not && <span className={s.hesapNot}>{not}</span>}
      </dt>
      <dd className={["num", risk && "risk"].filter(Boolean).join(" ")}>{deger}</dd>
    </div>
  );
}
