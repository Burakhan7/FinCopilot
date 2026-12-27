import s from "./Kutu.module.css";

export function Kutu({ tur = "normal", children, ...kalan }: { tur?: "normal" | "yumusak"; children: React.ReactNode } & React.HTMLAttributes<HTMLElement>) {
  return (
    <section className={[s.kutu, tur === "yumusak" && s.yumusak].filter(Boolean).join(" ")} {...kalan}>
      {children}
    </section>
  );
}
