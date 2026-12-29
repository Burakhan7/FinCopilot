import type { components } from "./api/sema";
import { tarih } from "./bicim";

export type Riza = components["schemas"]["ConsentDto"];

/** Bağlantıların özeti (kabuk ve Bugün): /consents'ten, istemcide hesap yok. */
export interface EsitlemeOzeti {
  /** yok: hiç onaylı ya da kapanmış bağlantı yok; kapali: onaylı (K) yok ama kapanmış (I/S) var. */
  baglanti: "yok" | "kapali" | "var";
  /** Onaylı bankaların verisinin eksiksiz olduğu anların en eskisi (her bankanın verisi en az buraya kadar). */
  enEski: string | null;
  /** Onaylı bankalardan birinde eşitleme sürüyor. */
  suruyor: boolean;
  /** İlk yüklemesi henüz bitmemiş onaylı bankalar. */
  ilkYukleme: string[];
  /** Bütün onaylı bankalar ilk yüklemede (henüz hiç veri yok). */
  hepsiIlkYuklemede: boolean;
  /** Son eşitlemesi başarısız olan onaylı bankalar (gizlenmez). */
  basarisiz: string[];
}

const BASARISIZ = new Set(["failed", "quota", "revoked"]);

export function esitlemeOzeti(rizalar: readonly Riza[]): EsitlemeOzeti {
  const k = rizalar.filter((r) => r.rizaDrm === "K");
  const kapanmis = rizalar.some((r) => r.rizaDrm === "I" || r.rizaDrm === "S");
  const zamanlar = k.map((r) => r.syncedUntil).filter((z): z is string => !!z);
  const enEski = zamanlar.length ? zamanlar.reduce((a, b) => (Date.parse(b) < Date.parse(a) ? b : a)) : null;
  const ilk = k.filter((r) => !r.syncedUntil && (!r.lastSync || r.lastSync.status === "running"));
  return {
    baglanti: k.length ? "var" : kapanmis ? "kapali" : "yok",
    enEski,
    suruyor: k.some((r) => r.lastSync?.status === "running"),
    ilkYukleme: ilk.map((r) => r.bankName),
    hepsiIlkYuklemede: k.length > 0 && ilk.length === k.length,
    basarisiz: k.filter((r) => r.lastSync && BASARISIZ.has(r.lastSync.status)).map((r) => r.bankName),
  };
}

/** "Son eşitleme 10:42" (bugünse saat, değilse gün + saat; İstanbul saati). */
export function sonEsitlemeMetni(o: EsitlemeOzeti, simdi = new Date()): string {
  if (o.suruyor) return "Eşitleniyor…";
  if (!o.enEski) return "Son eşitleme —";
  const bugun = tarih(simdi, "kisa") === tarih(o.enEski, "kisa");
  return `Son eşitleme ${tarih(o.enEski, bugun ? "saat" : "tarihSaat")}`;
}

export function basarisizMetni(o: EsitlemeOzeti): string | null {
  if (!o.basarisiz.length) return null;
  return o.basarisiz.length === 1 ? `${o.basarisiz[0]} eşitlenemedi` : `${o.basarisiz.length} banka eşitlenemedi`;
}

/**
 * POST /sync sonrası izleme: kuyruğa alınan bağlantının yeni çalışması (startedAt değişti) bitti mi. İstekten önceki
 * startedAt ile karşılaştırılır (iki saat karşılaştırılmaz).
 */
export function izlenenlerBitti(rizalar: readonly Riza[], onceki: ReadonlyMap<string, string | null>): boolean {
  for (const [id, once] of onceki) {
    const r = rizalar.find((x) => x.id === id);
    if (!r || r.rizaDrm !== "K") continue;
    const s = r.lastSync;
    if (!s || s.startedAt === once || s.status === "running") return false;
  }
  return true;
}
