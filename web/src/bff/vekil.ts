import "server-only";
import { type ArkaYanit, type Tokenlar, arkayaGonder, kodu } from "./arka";
import { ayarlar } from "./ayarlar";
import { CEREZ, cerezleriOku } from "./cerezler";
import { ETKINLIK_BASLIGI, kaydir, kilitliMi, sonEtkinlik } from "./kilit";
import { kaydet } from "./log";
import { iptalMi, oluIsaretle, oluMu, yenile } from "./oturum";

/** Ölü zincirle gelen yanıtlar bu süre içinde çerezleri yine siler (istek zaman aşımı 30 sn). */
const OLU_SILME_MS = 60_000;
import { apiYolu, kuralBul } from "./yollar";
import {
  BULUNAMADI,
  Cerezler,
  KILITLI,
  KOKEN_RED,
  OTURUM_BITTI,
  ULASILAMADI,
  guvenliYontem,
  kokenUygun,
  problem,
} from "./yanit";

/** Gövdeye SMS biletini ekler; istemcinin gönderdiği bilet yok sayılır. */
function bileteEkle(govde: string | undefined, bilet: string | undefined): string | undefined | null {
  let j: Record<string, unknown> = {};
  if (govde) {
    try {
      const p: unknown = JSON.parse(govde);
      if (!p || typeof p !== "object" || Array.isArray(p)) return null;
      j = p as Record<string, unknown>;
    } catch {
      return null;
    }
  }
  delete j.verificationToken;
  if (bilet) j.verificationToken = bilet;
  return JSON.stringify(j);
}

/**
 * /api/* → .NET API. Yalnız açık listedeki yöntem + yol. Token çerezden eklenir; süresi dolmuşsa tek uçuşta
 * yenilenir. 401 gövdesinde "code" varsa (yanlış PIN, kullanıcı yok…) yenileme ve tekrar yok, yanıt aynen gider;
 * yalnız invalid_refresh_token oturumu bitirir.
 *
 * Yenileme başarılı olduysa yeni token'lar, sonraki istek ne olursa olsun (zaman aşımı, bağlantı kopması, ikinci deneme)
 * yanıta yazılır: eski refresh token backend'de artık geçersiz, tarayıcıda kalırsa 30 sn kaydı bitince backend'e gider ve
 * oturum reuse_detected ile kapanır. Zincir iptal edildiyse (çıkış, yeniden giriş) `Cerezler.tokenlar` yazmaz.
 */
export async function vekil(istek: Request): Promise<Response> {
  const a = ayarlar();
  const c = new Cerezler(a);
  const yol = apiYolu(istek.url);
  const kural = yol ? kuralBul(istek.method, yol) : null;
  if (!yol || !kural) return c.yanit(BULUNAMADI());
  if (!guvenliYontem(istek.method) && !kokenUygun(istek, a)) return c.yanit(KOKEN_RED());

  const hedef = yol + new URL(istek.url).search;
  const icerik = istek.headers.get("content-type");
  let govde = guvenliYontem(istek.method) ? undefined : await istek.text();

  if (kural.acik) {
    const r = await arkayaGonder(istek.method, hedef, { govde, icerik });
    return c.yanit(r ?? ULASILAMADI());
  }

  const cerez = cerezleriOku(istek);
  const rt = cerez[CEREZ.yenileme];
  const simdi = Date.now();
  if (!rt) {
    c.oturumuTemizle();
    return c.yanit(OTURUM_BITTI());
  }
  const son = sonEtkinlik(cerez[CEREZ.etkin], a.anahtar.etkinlik);
  if (kilitliMi(son, simdi, a.kilitMs)) {
    // Kilitliyken yenileme yok, 30 sn kaydı kullanılmaz; access çerezi de silinir.
    c.sil(CEREZ.erisim);
    return c.yanit(KILITLI());
  }

  if (kural.bilet) {
    const yeni = bileteEkle(govde, cerez[CEREZ.bilet]);
    if (yeni === null) return c.yanit(problem(400, "invalid_body", "İstek gövdesi okunamadı."));
    govde = yeni;
  }

  /**
   * Oturum bitti: zincir BFF'de iptal edildiyse (çıkış/yeniden giriş) çerezlere dokunulmaz. Değilse çerezler silinir ve
   * zincir BFF'de de ölü işaretlenir: silme yanıtı tarayıcıya ulaşmasa da proxy bu çerezi oturum saymaz (döngü yok).
   */
  const bitti = (t: string) => {
    // Aynı anda reddedilen isteklerin hepsi siler (en çok istek zaman aşımı kadar sonra gelirler); çıkıştan ya da
    // yeni girişten sonra gelen eski istek yeni oturumun çerezlerine dokunmaz.
    if (!iptalMi(t) || oluMu(t, OLU_SILME_MS)) {
      c.oturumuTemizle();
      oluIsaretle(t);
    }
    return c.yanit(OTURUM_BITTI());
  };

  let yeni: Tokenlar | null = null;
  /** Yanıt: o ana kadar alınmış yeni token'lar her çıkışta yazılır. */
  const yanitla = (r: ArkaYanit) => {
    if (yeni) c.tokenlar(yeni);
    return c.yanit(r);
  };

  let erisim = cerez[CEREZ.erisim];
  if (!erisim) {
    const s = await yenile(rt);
    if (s.tur === "gecersiz") return bitti(rt);
    if (s.tur !== "tamam") return c.yanit(ULASILAMADI());
    yeni = s.tokenlar;
    erisim = yeni.erisim;
  }

  let r: ArkaYanit | null = await arkayaGonder(istek.method, hedef, { govde, erisim, icerik });
  if (!r) return yanitla(ULASILAMADI());

  if (r.durum === 401) {
    const kod = kodu(r.govde);
    if (kod === "invalid_refresh_token") return bitti(yeni?.yenileme ?? rt);
    if (kod === "user_not_found") {
      // Kullanıcı silinmiş: oturum biter, yanıt (backend'in mesajı) aynen gider; istemci girişe döner.
      if (!iptalMi(yeni?.yenileme ?? rt)) c.oturumuTemizle();
      return c.yanit(r);
    }
    if (!kod) {
      // Access token reddedildi (süresi doldu): bir kez yenile, bir kez tekrarla.
      const s = await yenile(yeni?.yenileme ?? rt);
      if (s.tur === "gecersiz") return bitti(yeni?.yenileme ?? rt);
      if (s.tur !== "tamam") return yanitla(ULASILAMADI());
      yeni = s.tokenlar;
      r = await arkayaGonder(istek.method, hedef, { govde, erisim: yeni.erisim, icerik });
      if (!r) return yanitla(ULASILAMADI());
      if (r.durum === 401 && !kodu(r.govde)) {
        kaydet("warn", "yeni_token_reddedildi", { yol: kural.sablon });
        return bitti(yeni.yenileme);
      }
    }
  }

  const kayan = kaydir(son!, istek.headers.get(ETKINLIK_BASLIGI), simdi, a.kilitMs);
  if (kayan !== null) c.etkin(kayan);
  if (kural.bilet && r.durum < 300) c.sil(CEREZ.bilet);
  return yanitla(r);
}
