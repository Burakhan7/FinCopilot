import { defineConfig } from "vitest/config";

// next build + next start üzerinde eşzamanlılık testi (önce: npm run build).
export default defineConfig({
  test: {
    include: ["tests/sunucu/**/*.test.ts"],
    environment: "node",
    testTimeout: 120_000,
    hookTimeout: 120_000,
    fileParallelism: false,
  },
});
