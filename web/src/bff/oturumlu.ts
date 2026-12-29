import "server-only";
import { type ArkaYanit, type Tokenlar, arkayaGonder, kodu } from "./arka";
import type { Ayarlar } from "./ayarlar";
import { CEREZ, cerezleriOku } from "./cerezler";
import { ETKINLIK_BASLIGI, kaydir, kilitliMi, sonEtkinlik } from "./kilit";
import { kaydet } from "./log";
import { iptalMi, oluIsaretle, oluMu, yenile } from "./oturum";
import { type Cerezler, KILITLI, OTURUM_BITTI, ULASILAMADI } from "./yanit";

/** Ölü zincirle gelen yanıtlar bu süre içinde çerezleri yine siler (istek zaman aşımı 30 sn). */
const OLU_SILME_MS = 60_000;

/**
 * Oturumlu backend istekleri (vekil ve banka uçları). Token çerezden eklenir; süresi dolmuşsa tek uçuşta yenilenir.
 * 401 gövdesinde "code" varsa (yanlış PIN, kullanıcı yok…) yenileme ve tekrar yok, yanıt aynen döner; yalnız
 * invalid_refresh_token oturumu bitirir. Bir BFF isteğinde birden çok backend çağrısı aynı zinciri kullanır (yenilenen
 * token sonraki çağrıya geçer, eski refresh token ikinci kez gitmez).
 *
 * Yenileme başarılı olduysa yeni token'lar, sonraki istek ne olursa olsun (zaman aşımı, bağlantı kopması, ikinci deneme)
 * yanıta yazılır: eski refresh token backend'de artık geçersiz, tarayıcıda kalırsa 30 sn kaydı bitince backend'e gider ve
 * oturum reuse_detected ile kapanır. Zincir iptal edildiyse (çıkış, yeniden giriş) `Cerezler.tokenlar` yazmaz.
 */
export class OturumluIstek {
  private yeni: Tokenlar | null = null;
  private bitti = false;
  private yanitAlindi = false;

  private constructor(
    private readonly istek: Request,
    private readonly c: Cerezler,
    private readonly a: Ayarlar,
    private readonly rt: string,
    private readonly erisim: string | undefined,
    private readonly son: number,
    private readonly simdi: number,
  ) {}

  /** Oturum yoksa ya da kilitliyse hata yanıtı (çerezler `c`'ye yazıldı). */
  static ac(istek: Request, c: Cerezler, a: Ayarlar): OturumluIstek | ArkaYanit {
    const cerez = cerezleriOku(istek);
    const rt = cerez[CEREZ.yenileme];
    if (!rt) {
      c.oturumuTemizle();
      return OTURUM_BITTI();
    }
    const simdi = Date.now();
    const son = sonEtkinlik(cerez[CEREZ.etkin], a.anahtar.etkinlik);
    if (kilitliMi(son, simdi, a.kilitMs)) {
      // Kilitliyken yenileme yok, 30 sn kaydı kullanılmaz; access çerezi de silinir.
      c.sil(CEREZ.erisim);
      return KILITLI();
    }
    return new OturumluIstek(istek, c, a, rt, cerez[CEREZ.erisim], son!, simdi);
  }

  private get guncelRt() {
    return this.yeni?.yenileme ?? this.rt;
  }

  /**
   * Oturum bitti: zincir BFF'de iptal edildiyse (çıkış/yeniden giriş) çerezlere dokunulmaz. Değilse çerezler silinir ve
   * zincir BFF'de de ölü işaretlenir: silme yanıtı tarayıcıya ulaşmasa da proxy bu çerezi oturum saymaz (döngü yok).
   */
  private oturumBitti(t: string): ArkaYanit {
    this.bitti = true;
    // Aynı anda reddedilen isteklerin hepsi siler (en çok istek zaman aşımı kadar sonra gelirler); çıkıştan ya da
    // yeni girişten sonra gelen eski istek yeni oturumun çerezlerine dokunmaz.
    if (!iptalMi(t) || oluMu(t, OLU_SILME_MS)) {
      this.c.oturumuTemizle();
      oluIsaretle(t);
    }
    return OTURUM_BITTI();
  }

  /** Oturum bu istekte bitti (sonraki çağrı yapılmamalı). */
  get oturumKapandi() {
    return this.bitti;
  }

  async gonder(yontem: string, hedef: string, s: { govde?: string; icerik?: string | null; etiket: string }): Promise<ArkaYanit> {
    if (this.bitti) return OTURUM_BITTI();
    let erisim = this.yeni?.erisim ?? this.erisim;
    if (!erisim) {
      const y = await yenile(this.guncelRt);
      if (y.tur === "gecersiz") return this.oturumBitti(this.guncelRt);
      if (y.tur !== "tamam") return ULASILAMADI();
      this.yeni = y.tokenlar;
      erisim = this.yeni.erisim;
    }

    let r: ArkaYanit | null = await arkayaGonder(yontem, hedef, { govde: s.govde, erisim, icerik: s.icerik });
    if (!r) return ULASILAMADI();

    if (r.durum === 401) {
      const kod = kodu(r.govde);
      if (kod === "invalid_refresh_token") return this.oturumBitti(this.guncelRt);
      if (kod === "user_not_found") {
        // Kullanıcı silinmiş: oturum biter, yanıt (backend'in mesajı) aynen gider; istemci girişe döner.
        this.bitti = true;
        if (!iptalMi(this.guncelRt)) this.c.oturumuTemizle();
        return r;
      }
      if (!kod) {
        // Access token reddedildi (süresi doldu): bir kez yenile, bir kez tekrarla.
        const y = await yenile(this.guncelRt);
        if (y.tur === "gecersiz") return this.oturumBitti(this.guncelRt);
        if (y.tur !== "tamam") return ULASILAMADI();
        this.yeni = y.tokenlar;
        r = await arkayaGonder(yontem, hedef, { govde: s.govde, erisim: this.yeni.erisim, icerik: s.icerik });
        if (!r) return ULASILAMADI();
        if (r.durum === 401 && !kodu(r.govde)) {
          kaydet("warn", "yeni_token_reddedildi", { yol: s.etiket });
          return this.oturumBitti(this.yeni.yenileme);
        }
      }
    }
    this.yanitAlindi = true;
    return r;
  }

  /**
   * Yanıt: o ana kadar alınmış yeni token'lar her çıkışta yazılır (oturum bitmediyse); backend yanıt verdiyse kilit
   * yalnız istemcinin bildirdiği son etkileşime kadar kayar (arka planda sorgu kilidi uzatmaz).
   */
  yanit(r: ArkaYanit): Response {
    if (!this.bitti) {
      if (this.yanitAlindi) {
        const kayan = kaydir(this.son, this.istek.headers.get(ETKINLIK_BASLIGI), this.simdi, this.a.kilitMs);
        if (kayan !== null) this.c.etkin(kayan);
      }
      if (this.yeni) this.c.tokenlar(this.yeni);
    }
    return this.c.yanit(r);
  }
}
