"use client";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { etkinlikKaydet } from "@/lib/api/istemci";
import { apiHatasiMi } from "@/lib/hata";
import { onbellekTemizleyiciAyarla } from "@/lib/oturumOlaylari";

/** TanStack Query + kullanıcı etkileşimi kaydı (kilit süresi yalnız etkileşimle uzar). Kilit/çıkışta önbellek silinir. */
export function Saglayicilar({ children }: { children: React.ReactNode }) {
  const [istemci] = useState(
    () =>
      new QueryClient({
        defaultOptions: {
          queries: {
            staleTime: 30_000,
            // 4xx tekrar denenmez (oturum, yetki, doğrulama); ağ/5xx bir kez.
            retry: (sayi, hata) => !(apiHatasiMi(hata) && hata.durum >= 400 && hata.durum < 500) && sayi < 1,
          },
        },
      }),
  );

  useEffect(() => {
    onbellekTemizleyiciAyarla(() => istemci.clear());
    return () => onbellekTemizleyiciAyarla(null);
  }, [istemci]);

  useEffect(() => {
    const kaydet = () => etkinlikKaydet();
    const olaylar = ["pointerdown", "keydown", "wheel", "touchstart"] as const;
    for (const o of olaylar) window.addEventListener(o, kaydet, { passive: true, capture: true });
    return () => {
      for (const o of olaylar) window.removeEventListener(o, kaydet, { capture: true });
    };
  }, []);

  return <QueryClientProvider client={istemci}>{children}</QueryClientProvider>;
}
