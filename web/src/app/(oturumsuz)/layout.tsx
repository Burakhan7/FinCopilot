import { OturumDinleyici } from "@/components/Giris/OturumDinleyici";

/** Giriş, kilit ve PIN sıfırlama ekranları (sayfa kapısı: src/proxy.ts). */
export default function OturumsuzYerlesim({ children }: { children: React.ReactNode }) {
  return (
    <>
      <OturumDinleyici />
      {children}
    </>
  );
}
