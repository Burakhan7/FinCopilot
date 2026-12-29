import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Ekran testlerinin sunucusu (sahte backend'le, port 3100) geliştirme sunucusunun yanında ayrı klasörde çalışır.
  // Orada geliştirme rozeti de kapalı (ekran görüntülerinde içeriğin üstüne binmesin).
  ...(process.env.WEB_DIST_DIR ? { distDir: process.env.WEB_DIST_DIR, devIndicators: false } : {}),
  poweredByHeader: false,
  // Bankadan dönüş adresi (/gkd-donus?rizaNo=…&drmKod=…&yetKod=…) geliştirme sunucusunun istek loguna yazılmaz; proxy
  // parametreleri şifreli çereze alıp parametresiz adrese yönlendirir (src/bff/banka.ts). Üretimde önündeki ters vekilin
  // (nginx…) erişim logu da sorguyu yazar: web/README.md.
  logging: { incomingRequests: { ignore: [/^\/gkd-donus(?:[/?#]|$)/] } },
  reactStrictMode: true,
  // Tarayıcı yalnız /api/* ile konuşur; .NET API'nin adresi sunucuda kalır (src/bff).
  async headers() {
    return [
      {
        source: "/:yol*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "Referrer-Policy", value: "same-origin" },
          { key: "X-Frame-Options", value: "DENY" },
        ],
      },
      // Bankadan dönüşte Referer'a bizim adresimiz de gitmesin.
      { source: "/gkd-donus", headers: [{ key: "Referrer-Policy", value: "no-referrer" }] },
    ];
  },
};

export default nextConfig;
