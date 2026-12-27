import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { StilVitrini } from "./StilVitrini";

export const metadata: Metadata = { title: "Stil" };

/** Bileşen vitrini: yalnız geliştirmede. Üretim derlemesinde 404. */
export default function Stil() {
  if (process.env.NODE_ENV === "production") notFound();
  return <StilVitrini />;
}
