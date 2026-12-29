import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { HareketPenceresi } from "@/components/Hareketler/HareketPenceresi";
import { guidMi, turMu } from "@/lib/hareketler";

export const metadata: Metadata = { title: "Hareket ayrıntısı" };

/** Hareket ayrıntısı penceresi kendi adresinde (geri tuşu kapatır); tür ve kimlik geçersizse 404. */
export default async function Ayrinti({ params }: { params: Promise<{ kind: string; id: string }> }) {
  const { kind, id } = await params;
  if (!turMu(kind) || !guidMi(id)) notFound();
  return <HareketPenceresi kind={kind} id={id.toLowerCase()} />;
}
