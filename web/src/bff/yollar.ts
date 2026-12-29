import "server-only";

/**
 * Vekilin açık listesi: yöntem + yol. Listede olmayan her şey 404 (ör. /olay-dinleme, /sistem-olay-dinleme,
 * /hangfire, /openapi, /auth/refresh). Token veren /auth/* uçları ayrı işleyicide (kimlik.ts).
 */
export interface Kural {
  yontem: "GET" | "POST" | "PUT" | "DELETE";
  sablon: string;
  /** Oturum ve kilit gerekmez. */
  acik?: boolean;
  /** Gövdeye SMS doğrulama biletini BFF ekler (PUT /me/tckn). */
  bilet?: boolean;
}

export const KURALLAR: readonly Kural[] = [
  { yontem: "GET", sablon: "/health", acik: true },
  { yontem: "GET", sablon: "/me" },
  { yontem: "PUT", sablon: "/me/tckn", bilet: true },
  { yontem: "GET", sablon: "/banks" },
  { yontem: "GET", sablon: "/consents" },
  { yontem: "GET", sablon: "/consents/{id}" },
  // Bağlantı başlatma ve bankadan dönüş yalnız BFF'den (banka.ts): dönüş adresi ve consentId tarayıcıdan alınmaz.
  { yontem: "DELETE", sablon: "/consents/{id}" },
  { yontem: "POST", sablon: "/sync" },
  { yontem: "GET", sablon: "/accounts" },
  { yontem: "GET", sablon: "/overview" },
  { yontem: "GET", sablon: "/cards" },
  { yontem: "GET", sablon: "/cards/cycles" },
  { yontem: "POST", sablon: "/cards/recommend" },
  { yontem: "GET", sablon: "/cards/{id}/payment-plan" },
  { yontem: "GET", sablon: "/kmh" },
  { yontem: "GET", sablon: "/forecast" },
  { yontem: "GET", sablon: "/safe-to-spend" },
  { yontem: "POST", sablon: "/simulate/expense" },
  { yontem: "GET", sablon: "/installments/schedule" },
  { yontem: "GET", sablon: "/obligations" },
  { yontem: "GET", sablon: "/alerts" },
  { yontem: "PUT", sablon: "/alerts/{id}/read" },
  { yontem: "GET", sablon: "/categories" },
  { yontem: "GET", sablon: "/transactions" },
  { yontem: "GET", sablon: "/transactions/{kind}/{id}" },
  { yontem: "PUT", sablon: "/transactions/{kind}/{id}/category" },
  { yontem: "GET", sablon: "/category-rules" },
  { yontem: "DELETE", sablon: "/category-rules/{id}" },
  { yontem: "GET", sablon: "/spending/breakdown" },
  { yontem: "GET", sablon: "/recurring" },
  { yontem: "POST", sablon: "/recurring" },
  { yontem: "PUT", sablon: "/recurring/{id}" },
  { yontem: "DELETE", sablon: "/recurring/{id}" },
];

const PARCA: Record<string, string> = {
  id: "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
  kind: "(?:account|card)",
};

const DERLENMIS = KURALLAR.map((k) => ({
  kural: k,
  desen: new RegExp(
    "^" +
      k.sablon.replace(/\{(\w+)\}/g, (_, ad: string) => {
        const p = PARCA[ad];
        if (!p) throw new Error(`Bilinmeyen yol parçası: ${ad}`);
        return p;
      }) +
      "$",
  ),
}));

/**
 * Ham istek adresinden `/api` sonrasını çıkarır. Kodlanmış karakter (%2e, %2f…), ters eğik çizgi, çift eğik
 * çizgi, nokta bölümü ya da sondaki eğik çizgi varsa null: normalize edilip geçirilmez.
 */
export function apiYolu(hamAdres: string, onek = "/api"): string | null {
  let yol: string;
  try {
    yol = new URL(hamAdres).pathname;
  } catch {
    return null;
  }
  if (!yol.startsWith(onek + "/")) return null;
  const kalan = yol.slice(onek.length);
  if (/[%\\]/.test(kalan) || kalan.includes("//") || kalan.endsWith("/")) return null;
  const parcalar = kalan.slice(1).split("/");
  if (parcalar.some((p) => !/^[A-Za-z0-9_-]+$/.test(p))) return null;
  return kalan;
}

export function kuralBul(yontem: string, yol: string): Kural | null {
  for (const d of DERLENMIS) if (d.kural.yontem === yontem && d.desen.test(yol)) return d.kural;
  return null;
}
