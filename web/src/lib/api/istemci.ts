import createClient, { type Middleware } from "openapi-fetch";
import type { paths } from "./sema";

/**
 * Tarayıcı istemcisi: yalnız /api/* (BFF). Token yok; çerezleri tarayıcı gönderir.
 *  - Son kullanıcı etkileşimi her istekte bildirilir; kilit süresi yalnız bununla uzar.
 *  - 401 session_expired → bir kez /giris, 423 locked → bir kez /kilit (döngü yok).
 */
export const ETKINLIK_BASLIGI = "x-fc-son-etkinlik";

let sonEtkinlik = 0;

/** Tıklama/tuş/dokunma (Saglayicilar dinler). */
export function etkinlikKaydet(ms = Date.now()) {
  sonEtkinlik = ms;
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
    if (sonEtkinlik > 0) request.headers.set(ETKINLIK_BASLIGI, String(sonEtkinlik));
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
