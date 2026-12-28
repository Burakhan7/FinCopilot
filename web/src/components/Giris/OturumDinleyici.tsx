"use client";
import { useEffect } from "react";
import { dinle } from "@/lib/oturumOlaylari";

/**
 * Giriş ve kilit ekranları: başka sekmede giriş, kilit açma, kilit ya da çıkış olunca sayfa yeniden yüklenir; sayfa
 * kapısı (proxy) doğru ekrana götürür.
 */
export function OturumDinleyici() {
  useEffect(() => dinle(() => window.location.reload()), []);
  return null;
}
