import "server-only";
import { createHash } from "node:crypto";
import type { ConsentDto } from "@/lib/banka";
import { type ArkaYanit, kodu } from "./arka";
import { type Ayarlar, ayarlar } from "./ayarlar";
import { CEREZ, cerezleriOku } from "./cerezler";
import type { CerezOkuyucu } from "./kapi";
import { OturumluIstek } from "./oturumlu";
import { coz, sifrele } from "./sifreli";
import { apiYolu } from "./yollar";
import { BULUNAMADI, Cerezler, KOKEN_RED, guvenliYontem, kokenUygun, problem } from "./yanit";

/**
 * Banka bağlama (W2). Tarayıcı consentId'yi, dönüş adresini ve bankadan dönen kodları hiç görmez:
 *  - fc_riza (30 dk): başlatılan bağlantı (consentId, banka, yöntem, banka sayfası). Yalnız `baslat` yazar.
 *  - fc_gkd (10 dk): bankanın /gkd-donus adresine eklediği rizaNo/drmKod/yetKod. Proxy, kilit ve oturum denetiminden
 *    önce yakalar (donusuYakala) ve parametresiz adrese yönlendirir; kodlar adreste, geçmişte, Referer'da ve logda kalmaz.
 *    Oturum bitince silinmez (girişten sonra sürer), çıkışta ve "Başka hesapla gir"de silinir.
 * İkisi de AES-256-GCM, anahtarlar HKDF ile ayrı amaçla (ayarlar.ts).
 */
export const DONUS_YOLU = "/gkd-donus";
export const RIZA_OMRU_SN = 30 * 60;
export const GKD_OMRU_SN = 10 * 60;
const SURUM = 1;

export type Yontem = "A" | "Y";

export interface BekleyenRiza {
  consentId: string;
  hhsKod: string;
  yontem: Yontem;
  /** Yalnız Y: bankanın sayfası (backend'in yanıtından; tarayıcıya yalnız /api/banka/git yönlendirmesiyle gider). */
  gkdUrl: string | null;
  /** D23: bağlı bankanın iznini yenileme (backend'e renew: true); dönüş ve sonuç Hesap ekranında. */
  yenile?: boolean;
  bitis: number;
}

export interface BankaDonusu {
  rizaNo: string;
  drmKod: string;
  yetKod: string | null;
  bitis: number;
}

const GUID = /^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$/;
const HHS_KOD = /^[0-9A-Za-z]{1,16}$/;

function rizaMi(j: unknown): j is BekleyenRiza {
  const r = j as Partial<BekleyenRiza> | null;
  return (
    !!r &&
    typeof r.consentId === "string" &&
    GUID.test(r.consentId) &&
    typeof r.hhsKod === "string" &&
    (r.yontem === "A" || r.yontem === "Y") &&
    (r.gkdUrl === null || typeof r.gkdUrl === "string") &&
    (r.yenile === undefined || typeof r.yenile === "boolean") &&
    typeof r.bitis === "number"
  );
}

function donusMu(j: unknown): j is BankaDonusu {
  const d = j as Partial<BankaDonusu> | null;
  return (
    !!d &&
    typeof d.rizaNo === "string" &&
    typeof d.drmKod === "string" &&
    (d.yetKod === null || typeof d.yetKod === "string") &&
    typeof d.bitis === "number"
  );
}

export function rizaCoz(deger: string | undefined, a: Ayarlar, simdi = Date.now()): BekleyenRiza | null {
  const r = coz(deger, SURUM, a.anahtar.riza, rizaMi);
  return r && r.bitis > simdi ? r : null;
}

export function donusCoz(deger: string | undefined, a: Ayarlar, simdi = Date.now()): BankaDonusu | null {
  const d = coz(deger, SURUM, a.anahtar.gkd, donusMu);
  return d && d.bitis > simdi ? d : null;
}

/** Sayfalar için (sunucu bileşeni): bekleyen bağlantı ve bekleyen banka dönüşü. Kodlar dışarı çıkmaz. */
export function bankaHali(c: CerezOkuyucu, a: Ayarlar) {
  const r = rizaCoz(c.get(CEREZ.riza)?.value, a);
  const d = donusCoz(c.get(CEREZ.gkd)?.value, a);
  return {
    bekleyen: r ? { hhsKod: r.hhsKod, yontem: r.yontem, yenile: r.yenile === true } : null,
    donusVar: d !== null,
  };
}

/**
 * Bankanın dönüş parametreleri: tanınan adlar, her biri karakter ve uzunluk sınırıyla (backend'in sınırları: rizaNo
 * 64, drmKod 128, yetKod 256). Kodlar base64 olabilir (`+`, `/`, `=`). rizaDrm/rizaIptDtyKod (bankada vazgeçildi)
 * saklanmaz: durum backend'den okunur.
 */
const ALANLAR: Record<string, { en: number; desen: RegExp }> = {
  rizaNo: { en: 64, desen: /^[A-Za-z0-9._-]+$/ },
  drmKod: { en: 128, desen: /^[A-Za-z0-9._~+/=-]+$/ },
  yetKod: { en: 256, desen: /^[A-Za-z0-9._~+/=-]+$/ },
  rizaDrm: { en: 1, desen: /^[BYKSI]$/ },
  rizaIptDtyKod: { en: 2, desen: /^[0-9]{2}$/ },
};
const SORGU_EN_COK = 1024;

export type YakalamaSonucu = "yazildi" | "riza-yok" | "bekleyen-var" | "gecersiz";

/**
 * Sorgu metni → ad/değer çiftleri. `URLSearchParams` `+`'yı boşluğa çevirir (form kodlaması); bankanın kodlamadığı
 * base64 `+`'sı kaybolurdu. Burada yalnız yüzde kodları çözülür, `+` olduğu gibi kalır (`%2B` de `+`). Çözülemeyen
 * yüzde kodlu değer null.
 */
export function sorguCiftleri(search: string): [string, string | null][] {
  const q = search.startsWith("?") ? search.slice(1) : search;
  if (!q) return [];
  const coz1 = (s: string) => {
    try {
      return decodeURIComponent(s);
    } catch {
      return null;
    }
  };
  return q
    .split("&")
    .filter(Boolean)
    .map((parca): [string, string | null] => {
      const i = parca.indexOf("=");
      const ad = coz1(i < 0 ? parca : parca.slice(0, i)) ?? "";
      return [ad, i < 0 ? "" : coz1(parca.slice(i + 1))];
    });
}

/**
 * /gkd-donus?… (proxy): parametreler yalnız bekleyen bağlantı varken ve bekleyen başka dönüş yokken çereze yazılır.
 * Rastgele bir bağlantı geçerli bir dönüşün üstüne yazamaz. Tanınmayan adlar yok sayılır (banka fazladan alan eklerse
 * tek kullanımlık kod kaybolmasın); tanınan bir ad tekrarlanırsa, uzun ya da biçimsizse dönüş hiç yazılmaz. Her durumda
 * parametresiz adrese yönlendirilir.
 */
export function donusuYakala(
  url: URL,
  c: CerezOkuyucu,
  a: Ayarlar,
  simdi = Date.now(),
): { sonuc: YakalamaSonucu; cerez?: string } {
  if (!rizaCoz(c.get(CEREZ.riza)?.value, a, simdi)) return { sonuc: "riza-yok" };
  if (donusCoz(c.get(CEREZ.gkd)?.value, a, simdi)) return { sonuc: "bekleyen-var" };
  if (url.search.length > SORGU_EN_COK) return { sonuc: "gecersiz" };
  const degerler: Record<string, string> = {};
  for (const [ad, v] of sorguCiftleri(url.search)) {
    const kural = Object.hasOwn(ALANLAR, ad) ? ALANLAR[ad] : undefined;
    if (!kural) continue;
    if (Object.hasOwn(degerler, ad) || v === null) return { sonuc: "gecersiz" };
    if (v.length > kural.en || !kural.desen.test(v)) return { sonuc: "gecersiz" };
    degerler[ad] = v;
  }
  if (!degerler.rizaNo || !degerler.drmKod) return { sonuc: "gecersiz" };
  const d: BankaDonusu = {
    rizaNo: degerler.rizaNo,
    drmKod: degerler.drmKod,
    yetKod: degerler.yetKod ?? null,
    bitis: simdi + GKD_OMRU_SN * 1000,
  };
  return { sonuc: "yazildi", cerez: sifrele(d, SURUM, a.anahtar.gkd) };
}

const JSON_YANIT = (durum: number, govde: unknown): ArkaYanit => ({
  durum,
  govde: JSON.stringify(govde),
  icerik: "application/json; charset=utf-8",
});

export const AKIS_YOK = () =>
  problem(404, "bank_flow_missing", "Bağlantı isteği bulunamadı ya da süresi doldu. Bağlantıyı yeniden başlat.");

const SON_DURUMLAR = new Set(["K", "I", "S"]);

function consentOku(r: ArkaYanit): ConsentDto | null {
  if (r.durum !== 200) return null;
  try {
    return JSON.parse(r.govde) as ConsentDto;
  } catch {
    return null;
  }
}

/**
 * Aynı dönüş (consent + drmKod) için callback bir kez: iki sekme aynı anda gelirse ikincisi birincinin sonucunu bekler;
 * biten dönüş 2 dk boyunca yeniden gönderilmez (durum okunur). Bellek: süreç başına (tek sunucu, W0 ile aynı varsayım).
 */
interface Ucuslar {
  ucan: Map<string, Promise<ArkaYanit>>;
  biten: Map<string, number>;
}
const g = globalThis as typeof globalThis & { __fincopilotDonus?: Ucuslar };
const BITEN_MS = 120_000;
function ucuslar(): Ucuslar {
  const u = (g.__fincopilotDonus ??= { ucan: new Map(), biten: new Map() });
  const simdi = Date.now();
  for (const [k, t] of u.biten) if (simdi - t > BITEN_MS) u.biten.delete(k);
  return u;
}

async function jsonGovde(istek: Request): Promise<Record<string, unknown> | null> {
  try {
    const j: unknown = JSON.parse((await istek.text()) || "{}");
    return j && typeof j === "object" && !Array.isArray(j) ? (j as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}

function gkdAdresiUygun(u: unknown): u is string {
  if (typeof u !== "string") return false;
  try {
    const p = new URL(u).protocol;
    return p === "https:" || p === "http:";
  } catch {
    return false;
  }
}

/** /api/banka/{baslat|durum|donus|git} */
export async function bankaIslemi(istek: Request): Promise<Response> {
  const a = ayarlar();
  const c = new Cerezler(a);
  const islem = apiYolu(istek.url, "/api/banka")?.slice(1) ?? "";
  const yontem = istek.method;
  const beklenen: Record<string, string> = { baslat: "POST", durum: "GET", donus: "POST", git: "GET" };
  if (beklenen[islem] !== yontem) return c.yanit(BULUNAMADI());
  if (!guvenliYontem(yontem) && !kokenUygun(istek, a)) return c.yanit(KOKEN_RED());

  const cerez = cerezleriOku(istek);
  const riza = rizaCoz(cerez[CEREZ.riza], a);

  if (islem === "git") {
    // Banka sayfasına tarayıcı gezinmesiyle (adres JavaScript'e inmez). Bekleyen Y bağlantısı yoksa listeye.
    const hedef = riza?.yontem === "Y" && riza.gkdUrl ? riza.gkdUrl : riza ? "/banka/onay" : "/banka?neden=sure";
    const b = new Headers({ location: hedef, "cache-control": "no-store", "referrer-policy": "no-referrer" });
    return new Response(null, { status: 303, headers: b });
  }

  if (islem === "baslat") {
    const govde = await jsonGovde(istek);
    const hhsKod = typeof govde?.hhsKod === "string" ? govde.hhsKod : "";
    const istenen: Yontem = govde?.yontem === "Y" ? "Y" : "A";
    const yenile = govde?.yenile === true;
    if (!HHS_KOD.test(hhsKod)) return c.yanit(problem(400, "invalid_body", "Banka seçilmedi."));
    const o = OturumluIstek.ac(istek, c, a);
    if (!(o instanceof OturumluIstek)) return c.yanit(o);
    // Dönüş adresi: kökeni denetlenmiş isteğin kökeni (çerezler ona ait). Backend listesinde değilse
    // redirect_uri_not_allowed döner.
    const redirectUri = `${istek.headers.get("origin")}${DONUS_YOLU}`;
    const gonder = (y: Yontem) =>
      o.gonder("POST", "/consents", {
        govde: JSON.stringify({ hhsKod, gkdYontem: y, redirectUri, ...(yenile ? { renew: true } : {}) }),
        icerik: "application/json",
        etiket: "/consents",
      });
    let r = await gonder(istenen);
    let gecildi = false;
    if (istenen === "A" && r.durum === 400 && kodu(r.govde) === "decoupled_not_supported" && !o.oturumKapandi) {
      // Banka uygulamadan onayı desteklemiyor: doğrudan bağlantıyla.
      r = await gonder("Y");
      gecildi = true;
    }
    if (r.durum >= 300) return o.yanit(r);
    let j: { consentId?: unknown; gkdYontem?: unknown; gkdUrl?: unknown };
    try {
      j = JSON.parse(r.govde) as typeof j;
    } catch {
      return o.yanit(problem(502, "backend_unavailable", "Sunucunun yanıtı okunamadı. Biraz sonra tekrar dene."));
    }
    const y: Yontem = j.gkdYontem === "Y" ? "Y" : "A";
    if (typeof j.consentId !== "string" || !GUID.test(j.consentId) || (y === "Y" && !gkdAdresiUygun(j.gkdUrl)))
      return o.yanit(problem(502, "backend_unavailable", "Sunucunun yanıtı okunamadı. Biraz sonra tekrar dene."));
    const yeni: BekleyenRiza = {
      consentId: j.consentId,
      hhsKod,
      yontem: y,
      gkdUrl: y === "Y" ? (j.gkdUrl as string) : null,
      ...(yenile ? { yenile: true } : {}),
      bitis: Date.now() + RIZA_OMRU_SN * 1000,
    };
    c.yaz(CEREZ.riza, sifrele(yeni, SURUM, a.anahtar.riza), RIZA_OMRU_SN);
    c.sil(CEREZ.gkd);
    return o.yanit(JSON_YANIT(200, { yontem: y, yontemDegisti: gecildi, sonraki: y === "Y" ? "/api/banka/git" : "/banka/onay" }));
  }

  // durum ve donus: bekleyen bağlantı şart.
  if (!riza) {
    c.sil(CEREZ.riza);
    c.sil(CEREZ.gkd);
    return c.yanit(AKIS_YOK());
  }
  const o = OturumluIstek.ac(istek, c, a);
  if (!(o instanceof OturumluIstek)) return c.yanit(o);
  const yol = `/consents/${riza.consentId}`;

  /** Durumu okur; son duruma ulaştıysa (K/I/S) ya da bağlantı bu kullanıcının değilse çerezler biter. */
  const durumOku = async (): Promise<ArkaYanit> => {
    const r = await o.gonder("GET", yol, { etiket: "/consents/{id}" });
    const dto = consentOku(r);
    if ((dto && SON_DURUMLAR.has(dto.rizaDrm)) || (r.durum === 404 && kodu(r.govde) === "consent_not_found")) {
      c.sil(CEREZ.riza);
      c.sil(CEREZ.gkd);
    }
    return r;
  };

  if (islem === "durum") return o.yanit(await durumOku());

  // donus
  const donus = donusCoz(cerez[CEREZ.gkd], a);
  if (!donus) return o.yanit(await durumOku());
  const anahtar = `${riza.consentId}:${createHash("sha256").update(donus.drmKod).digest("base64url")}`;
  const u = ucuslar();
  if (u.biten.has(anahtar)) {
    c.sil(CEREZ.gkd);
    return o.yanit(await durumOku());
  }
  let ucus = u.ucan.get(anahtar);
  const ilk = !ucus;
  if (!ucus) {
    ucus = o
      .gonder("POST", `${yol}/callback`, {
        govde: JSON.stringify({ rizaNo: donus.rizaNo, drmKod: donus.drmKod, yetKod: donus.yetKod }),
        icerik: "application/json",
        etiket: "/consents/{id}/callback",
      })
      .finally(() => u.ucan.delete(anahtar));
    u.ucan.set(anahtar, ucus);
  }
  const r = await ucus;
  const kod = r.durum >= 300 ? kodu(r.govde) : null;
  if (r.durum < 300 || kod === "consent_not_pending") u.biten.set(anahtar, Date.now());

  if (!ilk || kod === "consent_not_pending") {
    // Başka sekme gönderdi ya da dönüş daha önce işlendi: sonuç backend'deki durum.
    c.sil(CEREZ.gkd);
    return o.yanit(r.durum < 300 && ilk ? r : await durumOku());
  }
  if (r.durum < 300) {
    c.sil(CEREZ.gkd);
    const dto = consentOku(r);
    if (dto && SON_DURUMLAR.has(dto.rizaDrm)) c.sil(CEREZ.riza);
    return o.yanit(r);
  }
  if (kod === "bank_error") {
    // Banka callback'i reddetti; geçici olabilir (drmKod backend'de harcanmadı). Gerçek durum okunur: kapandıysa (I/S)
    // nedeni, bağlandıysa (K) eşitleme; hâlâ bekliyorsa ya da durum okunamazsa dönüş çerezi kalır, "Tekrar dene".
    const d = await durumOku();
    const dto = consentOku(d);
    const bitti = (dto && SON_DURUMLAR.has(dto.rizaDrm)) || (d.durum === 404 && kodu(d.govde) === "consent_not_found");
    if (bitti || o.oturumKapandi || d.durum === 401) return o.yanit(d);
    return o.yanit(r);
  }
  if (kod === "consent_not_found") {
    c.sil(CEREZ.riza);
    c.sil(CEREZ.gkd);
  } else if (r.durum === 400) {
    // drmKod uyuşmadı ya da biçim hatası: aynı dönüş bir daha denenmez.
    c.sil(CEREZ.gkd);
  }
  // Ağ hatası, 5xx, oturum bitti ya da kilit: dönüş durur (girişten / PIN'den sonra yeniden denenir).
  return o.yanit(r);
}
