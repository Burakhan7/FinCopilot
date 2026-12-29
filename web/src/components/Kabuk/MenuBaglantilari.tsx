"use client";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef } from "react";

export const MENU = [
  { yol: "/", ad: "Bugün" },
  { yol: "/hareketler", ad: "Hareketler" },
  { yol: "/kartlar", ad: "Kartlar" },
  { yol: "/plan", ad: "Plan" },
  { yol: "/takvim", ad: "Takvim" },
  { yol: "/hesap", ad: "Hesap" },
] as const;

/** Bugün'ün alt sayfaları (menüde Bugün seçili kalır). */
const BUGUN_ALTI = ["/gunluk-limit", "/uyarilar"];

export function seciliMi(yol: string, mevcut: string): boolean {
  if (yol === "/") return mevcut === "/" || BUGUN_ALTI.includes(mevcut);
  return mevcut === yol || mevcut.startsWith(yol + "/");
}

/**
 * Seçili sekmeyi yatay kayan menüde görünür yapar (390 px'te "Takv" kesilmesin). Yalnız menünün kendi
 * `scrollLeft`'i değişir; `scrollIntoView` sayfayı da kaydırabildiği için kullanılmaz.
 */
export function seciliyiGoster(menu: HTMLElement, secili: HTMLElement) {
  const bas = secili.getBoundingClientRect().left - menu.getBoundingClientRect().left + menu.scrollLeft;
  const son = bas + secili.offsetWidth;
  if (bas < menu.scrollLeft) menu.scrollLeft = Math.max(0, bas - 16);
  else if (son > menu.scrollLeft + menu.clientWidth) menu.scrollLeft = son - menu.clientWidth + 16;
}

export function MenuBaglantilari({ sinif }: { sinif?: string }) {
  const mevcut = usePathname() ?? "/";
  const menu = useRef<HTMLElement>(null);
  useEffect(() => {
    const m = menu.current;
    const secili = m?.querySelector<HTMLElement>('a[aria-current="page"]');
    if (m && secili) seciliyiGoster(m, secili);
  }, [mevcut]);
  return (
    <nav ref={menu} className={sinif} aria-label="Ana menü">
      {MENU.map((m) => (
        <Link key={m.yol} href={m.yol} aria-current={seciliMi(m.yol, mevcut) ? "page" : undefined}>
          {m.ad}
        </Link>
      ))}
    </nav>
  );
}
