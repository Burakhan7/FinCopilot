import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  // Ekran testlerinin sunucusu (sahte backend'le, port 3100) geliştirme sunucusunun yanında ayrı klasörde çalışır.
  // Orada geliştirme rozeti de kapalı (ekran görüntülerinde içeriğin üstüne binmesin).
  ...(process.env.WEB_DIST_DIR ? { distDir: process.env.WEB_DIST_DIR, devIndicators: false } : {}),
  poweredByHeader: false,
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
    ];
  },
};

export default nextConfig;
