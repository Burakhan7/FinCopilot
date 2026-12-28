import { defineConfig, globalIgnores } from "eslint/config";
import nextVitals from "eslint-config-next/core-web-vitals";
import nextTs from "eslint-config-next/typescript";

export default defineConfig([
  ...nextVitals,
  ...nextTs,
  globalIgnores([
    ".next/**",
    ".next-ekran/**",
    "out/**",
    "next-env.d.ts",
    "src/lib/api/sema.d.ts",
    "playwright-report/**",
    "test-results/**",
    "tests/ekran/cikti/**",
  ]),
]);
