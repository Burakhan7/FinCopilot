import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { EkstreEkrani } from "@/components/Kartlar/EkstreEkrani";
import { guidMi } from "@/lib/hareketler";

export const metadata: Metadata = { title: "Ekstre ve ödeme seçenekleri" };

/** Kartın ekstresi ve ödeme planı; kimlik GUID değilse 404 (backend'e gitmez). */
export default async function Sayfa({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!guidMi(id)) notFound();
  return <EkstreEkrani id={id.toLowerCase()} />;
}
