"use client";
import { tarih, tutar } from "@/lib/bicim";
import { type Aktarim, type Donem, aktarimSatirlari, donemBasligi } from "@/lib/plan";
import { Etiket } from "../Etiket";
import s from "./Plan.module.css";

/**
 * Önleyici aktarım (D20): metin ve adımlar backend'den aynen, tutarlar `balances`'tan (istemci hesaplamaz). "Aktarmazsan" ve
 * "Aktarırsan" sütunları seçilen dönemin tahmini (başlık dönemi söyler); aktarım tutarı dönemle değişmez. Düğme yok: aktarımı
 * kullanıcı bankanın uygulamasından yapar. 0'ın altında kalan kısım varsa (`shortfall`) açıkça yazılır.
 */
export function Aktarimlar({ liste, donem }: { liste: Aktarim[]; donem: Donem }) {
  return (
    <section className={s.bolum} aria-labelledby="aktarim-baslik" data-aktarimlar="">
      <h2 id="aktarim-baslik" className="baslik2">
        {liste.length > 1 ? "Para aktarma önerileri" : "Para aktarma önerisi"}
      </h2>
      {liste.map((a) => (
        <AktarimKarti key={`${a.accountId}:${a.before}`} a={a} donem={donem} />
      ))}
      <p className={`${s.not} ikincil`}>
        Aktarım tutarı seçtiğin dönemle değişmez; en düşük bakiyeler {donem} günlük tahminden. Aktarımı bankanın uygulamasından yaparsın.
      </p>
    </section>
  );
}

function AktarimKarti({ a, donem }: { a: Aktarim; donem: Donem }) {
  const satirlar = aktarimSatirlari(a);
  return (
    <div className={s.aktarim} data-aktarim={a.accountId} data-aktarim-tutari={a.amount}>
      <p className={s.aktarimMetni}>{a.text}</p>
      {a.shortfall > 0 && (
        <p className={s.eksikSerit} data-eksik="">
          <Etiket tur="kirmizi">{tutar(a.shortfall)} eksik</Etiket> Bu aktarımdan sonra da hesap eksiye düşüyor; başka hesaplarında yeterli para yok.
        </p>
      )}
      <div className={s.tabloKap}>
        <table className={`${s.tablo} ${s.yigin}`}>
          <thead>
            <tr>
              <th scope="col">Hesap</th>
              <th scope="col" className={s.sag}>
                Bugün
              </th>
              <th scope="col" className={s.sag}>
                Aktarmazsan
                <small>{donemBasligi(donem)}</small>
              </th>
              <th scope="col" className={s.sag}>
                Aktarırsan
                <small>{donemBasligi(donem)}</small>
              </th>
            </tr>
          </thead>
          <tbody>
            {satirlar.map((b) => (
              <tr key={b.accountId} data-bakiye={b.role}>
                <th scope="row">
                  <b>{b.bankName}</b>
                  <small>
                    {b.name} · {b.role === "target" ? "aktarılacak hesap" : "kaynak"}
                  </small>
                </th>
                <td className={`${s.sag} num`} data-baslik="Bugün">
                  {tutar(b.today)}
                </td>
                <td className={`${s.sag} num ${b.lowestWithout < 0 ? "risk" : ""}`} data-baslik={`Aktarmazsan, ${donemBasligi(donem)}`}>
                  {tutar(b.lowestWithout)}
                  <small>{tarih(b.lowestWithoutDate, "gunAy")}</small>
                </td>
                <td className={`${s.sag} num ${b.lowestWith < 0 ? "risk" : ""}`} data-baslik={`Aktarırsan, ${donemBasligi(donem)}`}>
                  {tutar(b.lowestWith)}
                  <small>{tarih(b.lowestWithDate, "gunAy")}</small>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <ol className={s.adimlar}>
        {a.steps.map((x, i) => (
          <li key={i}>{x.text}</li>
        ))}
      </ol>
    </div>
  );
}
