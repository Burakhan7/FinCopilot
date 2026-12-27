import Link from "next/link";
import { BosHal } from "./Hal";
import s from "./YerTutucu.module.css";

export function YerTutucu({ baslik, metin }: { baslik: string; metin: string }) {
  return (
    <main className={s.sayfa}>
      <BosHal baslik={baslik} metin={metin} simge="saat" eylem={<Link href="/">Ana sayfaya dön</Link>} />
    </main>
  );
}
