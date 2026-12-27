import { Kabuk } from "@/components/Kabuk/Kabuk";

// W0: sayfalar korumasız (veriyi BFF korur). Giriş/kilit yönlendirmesi W1'in ilk işi.
export default function UygulamaYerlesimi({ children }: { children: React.ReactNode }) {
  return <Kabuk>{children}</Kabuk>;
}
