import type { ApiHatasi } from "./lib/hata";

/** Sorgu işlevleri (lib/bankaIstemcisi.ts oku) hatayı ApiHatasi olarak fırlatır. */
declare module "@tanstack/react-query" {
  interface Register {
    defaultError: ApiHatasi;
  }
}
