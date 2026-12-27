import type { Metadata, Viewport } from "next";
import localFont from "next/font/local";
import { cookies } from "next/headers";
import { Saglayicilar } from "@/components/Saglayicilar";
import { TEMA_CEREZI, temaOku, temaOzniteligi } from "@/lib/tema";
import "./globals.css";

// Archivo değişken yazı tipi projeden sunulur (src/fonts, OFL). Genişlik ekseni 62–125: font-stretch çalışır.
const archivo = localFont({
  src: "../fonts/Archivo-Variable.woff2",
  weight: "100 900",
  style: "normal",
  display: "swap",
  variable: "--font-archivo",
  declarations: [{ prop: "font-stretch", value: "62% 125%" }],
});

export const metadata: Metadata = {
  title: { default: "FinCopilot", template: "%s · FinCopilot" },
  description: "Bankadan bağımsız kişisel finans koçu",
  robots: { index: false, follow: false },
};

export const viewport: Viewport = { width: "device-width", initialScale: 1 };

export default async function KokYerlesim({ children }: { children: React.ReactNode }) {
  const tema = temaOku((await cookies()).get(TEMA_CEREZI)?.value);
  return (
    <html lang="tr" data-theme={temaOzniteligi(tema)} className={archivo.variable}>
      <body>
        <Saglayicilar>{children}</Saglayicilar>
      </body>
    </html>
  );
}
