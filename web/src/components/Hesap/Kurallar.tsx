"use client";
import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { type KategoriKurali, kuralAltMetni, kuralSilindiMetni } from "@/lib/hesap";
import { kuralSil } from "@/lib/hesapIstemcisi";
import { HataHal } from "../Hal";
import { Satir } from "../Satir";
import s from "./Hesap.module.css";
import { KURALLAR, useKurallar, useVeriyiTazele } from "./veri";

/**
 * Kategori kuralların (/category-rules): "bu işyerinin hepsine uygula" ile oluşan kişisel kurallar; işyeri ya da kişi,
 * kategori, kaç hareketi etkilediği. Silince kuralın değiştirdiği hareketler otomatik kategoriye döner; kaç tane olduğu
 * backend'in `reset` sayısıyla yazılır. Kategori sorusu yok (D10): yalnız kullanıcının kendi kuralları.
 */
export function KurallarBolumu() {
  const q = useKurallar();
  const qc = useQueryClient();
  const tazele = useVeriyiTazele();
  const [siliniyor, setSiliniyor] = useState<string | null>(null);
  const [bildirim, setBildirim] = useState<{ metin: string; hata?: boolean } | null>(null);

  async function sil(k: KategoriKurali) {
    setSiliniyor(k.id);
    setBildirim(null);
    const r = await kuralSil(k.id);
    setSiliniyor(null);
    if (!r.tamam) {
      setBildirim({ metin: r.hata.kod === "rule_not_found" ? "Bu kural zaten silinmiş." : r.hata.baslik, hata: r.hata.kod !== "rule_not_found" });
      void qc.invalidateQueries({ queryKey: KURALLAR });
      return;
    }
    qc.setQueryData<KategoriKurali[]>(KURALLAR, (l) => l?.filter((x) => x.id !== k.id));
    setBildirim({ metin: kuralSilindiMetni(k.label, r.veri.reset) });
    void tazele();
  }

  return (
    <section className={s.bolum} aria-labelledby="kurallar-baslik" data-kurallar="">
      <h2 id="kurallar-baslik" className="baslik2">
        Kategori kuralların
      </h2>
      <p className={s.altBaslik}>Bir işyerinin bütün hareketlerine verdiğin kategori burada durur.</p>
      <p className={[s.bildirim, bildirim?.hata && s.bildirimHata].filter(Boolean).join(" ")} role="status" aria-live="polite" data-bildirim="">
        {bildirim?.metin ?? ""}
      </p>
      {q.isPending ? (
        <div className={s.iskelet} style={{ height: 120 }} role="status">
          <span className="gorunmez">Kurallar yükleniyor</span>
        </div>
      ) : q.isError ? (
        <HataHal baslik="Kuralların alınamadı." metin={q.error.baslik} tekrar={() => void q.refetch()} />
      ) : q.data.length === 0 ? (
        <p className="ikincil" data-kural-yok="">
          Henüz kuralın yok. Bir hareketin kategorisini değiştirirken &ldquo;Bu işyerinin hepsine uygula&rdquo;yı seçersen burada görünür.
        </p>
      ) : (
        <div>
          {q.data.map((k) => (
            <div key={k.id} data-kural={k.id}>
              <Satir
                simge={k.label}
                baslik={k.label}
                alt={kuralAltMetni(k)}
                deger={
                  <button
                    type="button"
                    className={s.kirmiziBag}
                    onClick={() => void sil(k)}
                    disabled={siliniyor !== null}
                    aria-label={`${k.label} kuralını sil`}
                    data-sil={k.id}
                  >
                    {siliniyor === k.id ? "Siliniyor…" : "Sil"}
                  </button>
                }
              />
            </div>
          ))}
        </div>
      )}
    </section>
  );
}
