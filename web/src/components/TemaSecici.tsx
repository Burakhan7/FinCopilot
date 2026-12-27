"use client";
import { useSyncExternalStore } from "react";
import { type Tema, temaOku, temaUygula } from "@/lib/tema";
import s from "./TemaSecici.module.css";

const SECENEKLER: [Tema, string][] = [
  ["sistem", "Sistem"],
  ["acik", "Açık"],
  ["koyu", "Koyu"],
];

function abone(degisti: () => void) {
  const g = new MutationObserver(degisti);
  g.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
  return () => g.disconnect();
}

export function TemaSecici() {
  // Sunucuda seçili gösterilmez; tarayıcıda <html data-theme>'dan okunur (hidrasyon uyuşmazlığı olmaz).
  const tema = useSyncExternalStore(
    abone,
    () => temaOku(document.documentElement.dataset.theme),
    () => null,
  );
  return (
    <div className={s.secici} role="group" aria-label="Tema">
      {SECENEKLER.map(([t, ad]) => (
        <button key={t} type="button" aria-pressed={tema === t} onClick={() => temaUygula(t)}>
          {ad}
        </button>
      ))}
    </div>
  );
}
