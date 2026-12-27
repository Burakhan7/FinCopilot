import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
      // server-only, React Server ortamı dışında içe aktarılınca hata verir; testte boş modül.
      "server-only": fileURLToPath(new URL("./tests/destek/bos.ts", import.meta.url)),
    },
  },
  test: {
    include: ["tests/birim/**/*.test.{ts,tsx}"],
    environment: "node",
    env: {
      WEB_SESSION_SECRET: "test-gizli-anahtar-en-az-otuz-iki-karakter",
      WEB_ORIGIN: "http://localhost:3000",
    },
  },
});
