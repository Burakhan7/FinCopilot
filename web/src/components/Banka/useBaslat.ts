"use client";
import { useRouter } from "next/navigation";
import { useCallback, useRef, useState } from "react";
import { type BankaEylemi, bankaHataEylemi } from "@/lib/banka";
import { bankaIste, bankaSayfasinaGit } from "@/lib/bankaIstemcisi";

/**
 * Bağlantıyı başlatır (POST /api/banka/baslat): önce banka uygulamasından onay (A), banka desteklemiyorsa BFF
 * bağlantıyla (Y) yeniden ister. A → bekleme ekranı; Y → banka sayfası (/api/banka/git yönlendirmesiyle: adres
 * tarayıcı JavaScript'ine inmez). Kimlik numarası yoksa kimlik adımına. `yenile`: bağlı bankanın iznini yenile (D23).
 */
export function useBaslat() {
  const router = useRouter();
  const [hata, setHata] = useState<BankaEylemi | null>(null);
  const [ucusta, setUcusta] = useState<string | null>(null);
  const kilit = useRef(false);

  const baslat = useCallback(
    async (hhsKod: string, yontem?: "Y", yenile = false) => {
      if (kilit.current) return;
      kilit.current = true;
      setUcusta(hhsKod);
      setHata(null);
      const r = await bankaIste<{ yontem: "A" | "Y"; sonraki: string }>("baslat", { hhsKod, ...(yontem ? { yontem } : {}), ...(yenile ? { yenile } : {}) });
      if (r.tamam) {
        if (r.veri.yontem === "Y") bankaSayfasinaGit();
        else router.push(r.veri.sonraki);
        return;
      }
      kilit.current = false;
      setUcusta(null);
      const e = bankaHataEylemi(r.hata);
      if (e.tur === "kimlik") router.push(`/banka/kimlik/${encodeURIComponent(hhsKod)}`);
      else if (e.tur !== "oturum") setHata(e);
    },
    [router],
  );

  return { baslat, hata, ucusta, temizle: () => setHata(null) };
}
