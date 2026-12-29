import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { KategoriPenceresi } from "@/components/Hareketler/KategoriPenceresi";
import { guidMi, turMu } from "@/lib/hareketler";

export const metadata: Metadata = { title: "Kategori seç" };

export default async function Kategori({ params }: { params: Promise<{ kind: string; id: string }> }) {
  const { kind, id } = await params;
  if (!turMu(kind) || !guidMi(id)) notFound();
  return <KategoriPenceresi kind={kind} id={id.toLowerCase()} />;
}
