import Link from "next/link";
import type { ButtonHTMLAttributes } from "react";
import s from "./Dugme.module.css";

export type DugmeTuru = "mavi" | "kirmizi" | "cerceveli";

export interface DugmeOzellik extends ButtonHTMLAttributes<HTMLButtonElement> {
  /** Kırmızı yalnız risk ve silme için (plan §2.4). */
  tur?: DugmeTuru;
  boyut?: "normal" | "kucuk";
  genis?: boolean;
  yukleniyor?: boolean;
}

export function Dugme({ tur = "mavi", boyut = "normal", genis, yukleniyor, className, children, disabled, ...kalan }: DugmeOzellik) {
  const siniflar = [s.dugme, tur !== "mavi" && s[tur], boyut === "kucuk" && s.kucuk, genis && s.genis, className]
    .filter(Boolean)
    .join(" ");
  return (
    <button type="button" className={siniflar} disabled={disabled || yukleniyor} aria-busy={yukleniyor || undefined} {...kalan}>
      {yukleniyor && <span className={s.donme} aria-hidden="true" />}
      {children}
    </button>
  );
}

/** Düğme görünümlü bağlantı (sayfa değiştiren eylem; içinde <button> yok). */
export function DugmeBag({
  href,
  tur = "mavi",
  boyut = "normal",
  genis,
  className,
  children,
}: {
  href: string;
  tur?: DugmeTuru;
  boyut?: "normal" | "kucuk";
  genis?: boolean;
  className?: string;
  children: React.ReactNode;
}) {
  const siniflar = [s.dugme, tur !== "mavi" && s[tur], boyut === "kucuk" && s.kucuk, genis && s.genis, className].filter(Boolean).join(" ");
  return (
    <Link href={href} className={siniflar}>
      {children}
    </Link>
  );
}
