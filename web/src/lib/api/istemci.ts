import createClient, { type Middleware } from "openapi-fetch";
import type { paths } from "./sema";

/**
 * Tarayıcı istemcisi: yalnız /api/* (BFF). Token yok; çerezleri tarayıcı gönderir.
 *  - Son kullanıcı etkileşiminden beri geçen süre her istekte bildirilir (ms; `performance.now()` ile, bilgisayar saati
 *    değişse de doğru); kilit süresi yalnız bununla uzar.
 *  - İstek gitmese de (okuma, kaydırma) etkin kullanıcı en çok dakikada bir hafif bildirim gönderir (POST
 *    /api/auth/etkin, backend'e gitmez). Yalnız oturum açıkken (uygulama kabuğu açar); giriş ekranlarında kapalı.
 *  - 401 session_expired → bir kez /giris, 423 locked → bir kez /kilit (döngü yok).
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
const bildirim = { acik: false, son: Number.NEGATIVE_INFINITY };

/** Uygulama kabuğu açar (oturum varken), kilit ve giriş ekranlarında kapalı. */
export function etkinlikBildirimiAc(acik: boolean) {
  bildirim.acik = acik;
  bildirim.son = Number.NEGATIVE_INFINITY;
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

/** Tıklama/tuş/dokunma/kaydırma (Saglayicilar dinler). `ms`: `performance.now()` birimi. */
export function etkinlikKaydet(ms = performance.now()) {
  sonEtkinlik = ms;
  if (bildirim.acik && ms - bildirim.son >= BILDIRIM_ARALIGI_MS) {
    bildirim.son = ms;
    void etkinlikBildir();
  }
}

type Git = (yol: string) => void;
const yonlendirme: { git: Git; yapildi: boolean } = {
  git: (yol) => window.location.assign(yol),
  yapildi: false,
};

/** Testler için. */
export function yonlendirmeAyarla(git: Git) {
  yonlendirme.git = git;
  yonlendirme.yapildi = false;
}

function birKezGit(yol: string) {
  if (yonlendirme.yapildi) return;
  if (typeof window !== "undefined" && window.location.pathname === yol) return;
  yonlendirme.yapildi = true;
  yonlendirme.git(yol);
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

/** BFF'nin oturum yanıtları: yalnız BFF kodlarına bakılır; yanlış PIN gibi 401'ler yönlendirmez. */
export async function oturumYanitiniIsle(r: Response): Promise<void> {
  if (r.status !== 401 && r.status !== 423) return;
  const kod = await koduOku(r);
  if (r.status === 401 && kod === "session_expired") birKezGit("/giris");
  else if (r.status === 423 && kod === "locked") birKezGit("/kilit");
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
