import createClient, { type Middleware } from "openapi-fetch";
import { kilitle, oturumBitti } from "../oturumOlaylari";
import type { paths } from "./sema";

export { yonlendirmeAyarla } from "../oturumOlaylari";

/**
 * Tarayıcı istemcisi: yalnız /api/* (BFF). Token yok; çerezleri tarayıcı gönderir.
 *  - Son kullanıcı etkileşiminden beri geçen süre her istekte bildirilir (ms; `performance.now()` ile, bilgisayar saati
 *    değişse de doğru); kilit süresi yalnız bununla uzar.
 *  - İstek gitmese de (okuma, kaydırma) etkin kullanıcı en çok dakikada bir hafif bildirim gönderir (POST
 *    /api/auth/etkin, backend'e gitmez). Yalnız oturum açıkken (uygulama kabuğu açar); giriş ekranlarında kapalı.
 *  - 401 session_expired ya da user_not_found → bir kez /giris, 423 locked → bir kez /kilit (döngü yok; önbellek
 *    temizlenir, diğer sekmeler izler: oturumOlaylari.ts).
 */
export const ETKINLIK_BASLIGI = "x-fc-etkinlik-once";

/** Son etkileşim, `performance.now()` biriminde (saat değişiminden etkilenmez); hiç yoksa null. */
let sonEtkinlik: number | null = null;

/** Başlık değeri: son etkileşimden beri geçen ms (hiç etkileşim yoksa null: başlık gönderilmez). */
export function gecenSure(): string | null {
  if (sonEtkinlik === null) return null;
  return String(Math.max(0, Math.round(performance.now() - sonEtkinlik)));
}

export const BILDIRIM_ARALIGI_MS = 60_000;
const bildirim = { acik: false, son: Number.NEGATIVE_INFINITY, aralik: BILDIRIM_ARALIGI_MS };

/**
 * Uygulama kabuğu açar (oturum varken), kilit ve giriş ekranlarında kapalı. Aralık kilit süresinin en çok beşte biri
 * (5 dk kilitte 1 dk): boşta duran başka sekme kilide kalan süreyi sorduğunda etkin sekmenin bildirimi gitmiş olur.
 */
export function etkinlikBildirimiAc(acik: boolean, kilitMs?: number) {
  bildirim.acik = acik;
  bildirim.son = Number.NEGATIVE_INFINITY;
  bildirim.aralik = kilitMs ? Math.min(BILDIRIM_ARALIGI_MS, Math.max(1_000, Math.floor(kilitMs / 5))) : BILDIRIM_ARALIGI_MS;
}

async function etkinlikBildir() {
  try {
    const r = await fetch("/api/auth/etkin", {
      method: "POST",
      headers: { [ETKINLIK_BASLIGI]: gecenSure() ?? "0" },
      credentials: "same-origin",
    });
    await oturumYanitiniIsle(r);
  } catch {
    // Ağ yok: sonraki etkileşimde ya da istekte yeniden denenir.
  }
}

export interface OturumDurumu {
  oturum: boolean;
  kilitli: boolean;
  kalanMs: number;
}

/**
 * Kilit zamanlayıcısı ve uyanma denetimi: BFF'ye sorar (backend'e gitmez). Bu sekmede etkileşim olduysa bildirir
 * (kilit uzar); olmadıysa yalnız sorar: başka sekmedeki etkinlik çerezi uzattıysa bu sekme kilitlenmez.
 * Ağ hatası fırlatır (çağıran içeriği kapalı tutar).
 */
export async function oturumDurumuSor(): Promise<OturumDurumu> {
  const gecen = gecenSure();
  const r = await fetch("/api/auth/etkin", {
    method: "POST",
    headers: gecen === null ? {} : { [ETKINLIK_BASLIGI]: gecen },
    credentials: "same-origin",
    cache: "no-store",
  });
  if (r.status === 423) return { oturum: true, kilitli: true, kalanMs: 0 };
  if (r.status === 401) return { oturum: false, kilitli: false, kalanMs: 0 };
  if (!r.ok) throw new Error(`durum ${r.status}`);
  return (await r.json()) as OturumDurumu;
}

/** Tıklama/tuş/dokunma/kaydırma (Saglayicilar dinler). `ms`: `performance.now()` birimi. */
export function etkinlikKaydet(ms = performance.now()) {
  sonEtkinlik = ms;
  if (bildirim.acik && ms - bildirim.son >= bildirim.aralik) {
    bildirim.son = ms;
    void etkinlikBildir();
  }
}

async function koduOku(r: Response): Promise<string | null> {
  try {
    const j: unknown = await r.clone().json();
    return j && typeof j === "object" && typeof (j as { code?: unknown }).code === "string"
      ? (j as { code: string }).code
      : null;
  } catch {
    return null;
  }
}

/**
 * BFF'nin oturum yanıtları: yalnız oturum kodlarına bakılır; yanlış PIN (invalid_pin) ya da hesap kilidi
 * (account_locked, backend'in 423'ü) yönlendirmez, hata çağırana döner.
 */
export async function oturumYanitiniIsle(r: Response): Promise<void> {
  if (r.status !== 401 && r.status !== 423) return;
  const kod = await koduOku(r);
  if (r.status === 401 && (kod === "session_expired" || kod === "user_not_found")) await oturumBitti();
  else if (r.status === 423 && kod === "locked") kilitle();
}

export const oturumAraKatmani: Middleware = {
  onRequest({ request }) {
    const gecen = gecenSure();
    if (gecen !== null) request.headers.set(ETKINLIK_BASLIGI, gecen);
    return request;
  },
  async onResponse({ response }) {
    await oturumYanitiniIsle(response);
    return response;
  },
};

export function istemciOlustur(tabanAdres = "/api", fetchFn?: typeof fetch) {
  const c = createClient<paths>({ baseUrl: tabanAdres, ...(fetchFn ? { fetch: fetchFn } : {}) });
  c.use(oturumAraKatmani);
  return c;
}

export const api = istemciOlustur();
