/**
 * Tarayıcıda oturum olayları: kilit, oturum sonu, çıkış, açılış. Her olayda TanStack Query önbelleği temizlenir,
 * diğer sekmelere yayınlanır (BroadcastChannel) ve sayfa tam yüklemeyle değişir (location.replace: eski sayfa ve
 * istemci yönlendirici önbelleği bellekte kalmaz). Döngü yok: bir sayfa ömründe en çok bir yönlendirme.
 */

type Git = (yol: string) => void;

export type OturumMesaji = { tur: "kilit" } | { tur: "cikis" } | { tur: "acildi" };

const durum: { git: Git; yapildi: boolean; temizleyici: (() => void) | null } = {
  git: (yol) => window.location.replace(yol),
  yapildi: false,
  temizleyici: null,
};

const KANAL = "fincopilot-oturum";
let kanal: BroadcastChannel | null | undefined;
function kanalAl(): BroadcastChannel | null {
  if (kanal === undefined) kanal = typeof BroadcastChannel === "undefined" ? null : new BroadcastChannel(KANAL);
  return kanal;
}

/** Testler için. */
export function yonlendirmeAyarla(git: Git) {
  durum.git = git;
  durum.yapildi = false;
}

/** Saglayicilar: QueryClient.clear. */
export function onbellekTemizleyiciAyarla(f: (() => void) | null) {
  durum.temizleyici = f;
}

export function onbellegiTemizle() {
  durum.temizleyici?.();
}

function birKezGit(yol: string) {
  if (durum.yapildi) return;
  if (typeof window !== "undefined" && window.location.pathname === yol.split("?")[0]) return;
  durum.yapildi = true;
  durum.git(yol);
}

/** Şu anki sayfa (yalnız yol; sunucu yine guvenliDonus ile denetler). */
function buradan(hedef: string): string {
  const yol = typeof window === "undefined" ? "/" : window.location.pathname;
  if (yol === "/" || /^\/(?:giris|kilit|pin-sifirla)(?:\/|$)/.test(yol)) return hedef;
  return `${hedef}?donus=${encodeURIComponent(yol)}`;
}

export function yayinla(m: OturumMesaji) {
  try {
    kanalAl()?.postMessage(m);
  } catch {
    // kanal kapalı
  }
}

/** Başka sekmelerden gelen olaylar; dinlemeyi bırakan işlev döner. */
export function dinle(f: (m: OturumMesaji) => void): () => void {
  const k = kanalAl();
  if (!k) return () => {};
  const h = (e: MessageEvent<OturumMesaji>) => f(e.data);
  k.addEventListener("message", h);
  return () => k.removeEventListener("message", h);
}

/** Sunucu kilitli dedi (423 locked ya da durum): önbellek temizlenir, sekmeler kilitlenir. */
export function kilitle(yay = true) {
  onbellegiTemizle();
  if (yay) yayinla({ tur: "kilit" });
  birKezGit(buradan("/kilit"));
}

/**
 * Oturum bitti (session_expired, user_not_found): önbellek temizlenir, BFF'den ölü zincirin çerezlerini silmesi istenir
 * (silme yanıtı kaybolduysa giriş ↔ uygulama döngüsü olmasın), sonra giriş.
 */
export async function oturumBitti(yay = true) {
  if (durum.yapildi) return;
  onbellegiTemizle();
  if (yay) yayinla({ tur: "cikis" });
  const hedef = buradan("/giris");
  durum.yapildi = true;
  try {
    await fetch("/api/auth/temizle", { method: "POST", credentials: "same-origin" });
  } catch {
    // ulaşılamadı: proxy ölü zinciri yine oturum saymaz
  }
  durum.yapildi = false;
  birKezGit(hedef);
}

/** Kullanıcı çıkış yaptı (yanıt geldi ya da gelmedi): her sekme girişe. */
export function cikisYapildi() {
  onbellegiTemizle();
  yayinla({ tur: "cikis" });
  birKezGit("/giris");
}

/** Giriş ya da kilit açma başarılı: diğer sekmelerdeki giriş/kilit ekranları yenilenir; bu sekme hedefe gider. */
export function oturumAcildi(hedef: string) {
  onbellegiTemizle();
  yayinla({ tur: "acildi" });
  durum.yapildi = false;
  birKezGit(hedef);
}
