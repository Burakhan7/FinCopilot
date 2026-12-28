import { defineConfig, devices } from "@playwright/test";

/**
 * Ekran testleri iki proje:
 *  - ekran: sahte backend'le (tests/destek/sahte-arka-uc.ts, test sürecinde 18181'de) ayrı bir geliştirme sunucusu
 *    (3100, ayrı derleme klasörü). Yatay taşma, ekran görüntüleri, giriş akışı ve hata kodları.
 *  - gercek: çalışan geliştirme ortamına (3000 → Api 8080, dev SMS kodu 123456) uçtan uca. Yalnız istenince:
 *    `npm run ekran:gercek` (ya da GERCEK_BACKEND=1).
 */
export const EKRAN_PORT = 3100;
export const SAHTE_ARKA_PORT = 18181;
const gercek = process.env.GERCEK_BACKEND === "1" || process.argv.includes("--project=gercek");

export default defineConfig({
  testDir: "tests/ekran",
  outputDir: "test-results",
  fullyParallel: false,
  workers: 1,
  reporter: "list",
  projects: [
    {
      name: "ekran",
      testIgnore: /gercek\.spec\.ts/,
      use: { baseURL: `http://localhost:${EKRAN_PORT}`, ...devices["Desktop Chrome"] },
    },
    ...(gercek
      ? [
          {
            name: "gercek",
            testMatch: /gercek\.spec\.ts/,
            timeout: 600_000,
            use: { baseURL: process.env.GERCEK_WEB ?? "http://localhost:3000", ...devices["Desktop Chrome"] },
          },
        ]
      : []),
  ],
  webServer: gercek
    ? undefined
    : {
        command: `npx next dev -p ${EKRAN_PORT}`,
        url: `http://localhost:${EKRAN_PORT}/api/auth/durum`,
        reuseExistingServer: !process.env.CI,
        timeout: 180_000,
        env: {
          WEB_DIST_DIR: ".next-ekran",
          API_BASE_URL: `http://127.0.0.1:${SAHTE_ARKA_PORT}`,
          WEB_ORIGIN: `http://localhost:${EKRAN_PORT}`,
          WEB_SESSION_SECRET: "ekran-testi-gizli-anahtar-otuz-iki-karakterden-uzun",
          // Kilit 30 sn: kendiliğinden kilit ve iki sekme testleri beklemeden çalışsın (gerçekte 5 dk).
          WEB_LOCK_MINUTES: "0.5",
        },
      },
});
