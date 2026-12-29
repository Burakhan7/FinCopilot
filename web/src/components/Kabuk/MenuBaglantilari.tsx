"use client";
import Link from "next/link";
import { usePathname } from "next/navigation";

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

export function MenuBaglantilari({ sinif }: { sinif?: string }) {
  const mevcut = usePathname() ?? "/";
  return (
    <nav className={sinif} aria-label="Ana menü">
      {MENU.map((m) => (
        <Link key={m.yol} href={m.yol} aria-current={seciliMi(m.yol, mevcut) ? "page" : undefined}>
          {m.ad}
        </Link>
      ))}
    </nav>
  );
}
