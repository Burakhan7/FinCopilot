"use client";
import { useEffect, useState } from "react";

/**
 * Kalan süre (ms): sunucunun verdiği kalan süreden, `performance.now()` ile (bilgisayar saati değişse de doğru).
 * `anahtar` değişince (yeni kod) sayım baştan.
 */
export function useGeriSayim(baslangicMs: number, anahtar: unknown = null): number {
  const tur = `${baslangicMs}|${String(anahtar)}`;
  const [gecen, setGecen] = useState<{ tur: string; ms: number }>({ tur, ms: 0 });
  useEffect(() => {
    if (baslangicMs <= 0) return;
    const t0 = performance.now();
    const z = setInterval(() => {
      const ms = performance.now() - t0;
      setGecen({ tur, ms });
      if (ms >= baslangicMs) clearInterval(z);
    }, 250);
    return () => clearInterval(z);
  }, [baslangicMs, tur]);
  return Math.max(0, baslangicMs - (gecen.tur === tur ? gecen.ms : 0));
}

/** 1:42 */
export function dakikaSaniye(ms: number): string {
  const sn = Math.ceil(ms / 1000);
  return `${Math.floor(sn / 60)}:${String(sn % 60).padStart(2, "0")}`;
}
