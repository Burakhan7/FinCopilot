"use client";
import { useEffect } from "react";
import { etkinlikBildirimiAc } from "@/lib/api/istemci";

/** Oturum açık sayfalarda hafif etkinlik bildirimini açar (giriş ve kilit ekranlarında kapalı kalır). */
export function EtkinlikBildirimi() {
  useEffect(() => {
    etkinlikBildirimiAc(true);
    return () => etkinlikBildirimiAc(false);
  }, []);
  return null;
}
