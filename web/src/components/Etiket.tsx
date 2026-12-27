import s from "./Etiket.module.css";

export function Etiket({ tur = "gri", children }: { tur?: "gri" | "mavi" | "kirmizi"; children: React.ReactNode }) {
  return <span className={[s.etiket, tur !== "gri" && s[tur]].filter(Boolean).join(" ")}>{children}</span>;
}
