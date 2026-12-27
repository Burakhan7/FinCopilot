import { defineConfig, devices } from "@playwright/test";

// Ekran görüntüleri ve yatay taşma denetimi (geliştirme sunucusunda: /stil yalnız orada açık).
export default defineConfig({
  testDir: "tests/ekran",
  outputDir: "test-results",
  fullyParallel: false,
  reporter: "list",
  use: { baseURL: "http://localhost:3000", ...devices["Desktop Chrome"] },
  webServer: {
    command: "npm run dev",
    url: "http://localhost:3000/stil",
    reuseExistingServer: true,
    timeout: 120_000,
  },
});
