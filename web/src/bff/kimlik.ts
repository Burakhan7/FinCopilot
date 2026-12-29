import "server-only";
import { randomUUID } from "node:crypto";
import { guvenliDonus } from "@/lib/donus";
import { ilkAd, telefonuMaskele, telefonuNormallestir } from "@/lib/kimlikKurallari";
import { ADIM_YOLU, AKIS_OMRU_SN, type Akis, type AkisAmaci, YENIDEN_GONDERME_MS, adim, akisCoz, akisSifrele } from "./akis";
import { type ArkaYanit, type Sonuc, arkayaGonder, kodu, tokenIste } from "./arka";
import { OturumluIstek } from "./oturumlu";
import { type Ayarlar, ayarlar } from "./ayarlar";
import { CEREZ, CIHAZ_OMRU_SN, cerezleriOku } from "./cerezler";
import { ETKINLIK_BASLIGI, kaydir, kilitliMi, sonEtkinlik } from "./kilit";
import { bekleVeGuncel, iptalEt, iptalMi, kilidiAc, oluIsaretle, oluMu } from "./oturum";
import { apiYolu } from "./yollar";
import {
  AKIS_BITTI,
  BULUNAMADI,
  Cerezler,
  KILITLI,
  KOKEN_RED,
  OTURUM_BITTI,
  ULASILAMADI,
  kokenUygun,
  problem,
} from "./yanit";

/**
 * /api/auth/* : token ve bilet veren uçlar. Token'lar ve SMS bileti yanıt gövdesinden çıkarılıp httpOnly çereze yazılır;
 * tarayıcıya yalnız sonuç döner. Cihaz kimliği ve platform ("web") BFF'den eklenir. /auth/refresh dışarı açık değil.
 *
 * Giriş akışı (W1): telefon yalnız ilk adımda (POST otp) gelir, sonrası şifreli akış çerezinden (akis.ts): challengeId,
 * numara ve bilet tarayıcıya inmez. Kayıt/giriş/sıfırlamada istemcinin gönderdiği telefon yok sayılır.
 */
const ISLEMLER = new Set(["otp", "otp/verify", "register", "login", "unlock", "pin/reset", "logout", "etkin", "temizle"]);
/** Girişten sonraki /me yalnız ad için: yavaşsa ya da düşerse giriş yine başarılı, ad çerezi boş kalır. */
const AD_ZAMAN_ASIMI_MS = 2_000;

type Govde = Record<string, unknown>;

async function jsonGovde(istek: Request): Promise<Govde | null> {
  try {
    const j: unknown = JSON.parse((await istek.text()) || "{}");
    return j && typeof j === "object" && !Array.isArray(j) ? (j as Govde) : null;
  } catch {
    return null;
  }
}

const metin = (v: unknown) => (typeof v === "string" ? v : "");

const JSON_YANIT = (durum: number, govde: unknown): ArkaYanit => ({
  durum,
  govde: JSON.stringify(govde),
  icerik: "application/json; charset=utf-8",
});
const BOS = (): ArkaYanit => ({ durum: 204, govde: "", icerik: null });

function cihazKimligi(cerez: Record<string, string>, c: Cerezler): string {
  const var_ = cerez[CEREZ.cihaz];
  if (var_ && /^[0-9a-f-]{36}$/.test(var_)) return var_;
  const yeni = randomUUID();
  c.yaz(CEREZ.cihaz, yeni, CIHAZ_OMRU_SN);
  return yeni;
}

function akisYaz(c: Cerezler, a: Ayarlar, akis: Akis) {
  c.yaz(CEREZ.akis, akisSifrele(akis, a.anahtar.akis), AKIS_OMRU_SN);
}

/** Yalnız ilk ad; çerez refresh token kadar yaşar. */
function adYaz(c: Cerezler, ad: string | null, omurSn: number) {
  const ilk = ilkAd(ad);
  if (ilk) c.yaz(CEREZ.ad, ilk, omurSn);
  else c.sil(CEREZ.ad);
}

async function adGetir(erisim: string): Promise<string | null> {
  const r = await arkayaGonder("GET", "/me", { erisim, zamanAsimiMs: AD_ZAMAN_ASIMI_MS });
  if (!r || r.durum !== 200) return null;
  try {
    return metin((JSON.parse(r.govde) as { fullName?: unknown }).fullName) || null;
  } catch {
    return null;
  }
}

/** Oturum açan uçların ortak sonu (kayıt, giriş, PIN sıfırlama, kilit açma). `hedef`: istemcinin gideceği sayfa. */
function oturumAcildi(
  s: Sonuc,
  c: Cerezler,
  eskiRt: string | undefined,
  yeniGiris: boolean,
  ad?: string | null,
  hedef = "/",
): Response {
  if (s.tur === "tamam") {
    // Yeni oturum: eski zincir BFF'de de biter, süren eski istekler çerez yazamaz.
    if (yeniGiris && eskiRt) iptalEt(eskiRt);
    c.tokenlar(s.tokenlar);
    c.etkin(Date.now());
    if (yeniGiris) {
      c.sil(CEREZ.bilet);
      c.sil(CEREZ.akis);
      adYaz(c, ad ?? null, (s.tokenlar.yenilemeBitis - Date.now()) / 1000);
    }
    return c.yanit(JSON_YANIT(200, { ok: true, hedef }));
  }
  if (s.tur === "red") return c.yanit(s.yanit);
  if (s.tur === "gecersiz") {
    if (!eskiRt || !iptalMi(eskiRt)) {
      c.oturumuTemizle();
      if (eskiRt) oluIsaretle(eskiRt);
    }
    return c.yanit(OTURUM_BITTI());
  }
  return c.yanit(ULASILAMADI());
}

/** Oturum ve kilit durumu (backend'e gitmez). kalanMs: kilide kalan süre (istemci zamanlayıcısı için). */
function durumYaniti(cerez: Record<string, string>, a: Ayarlar): { oturum: boolean; kilitli: boolean; kalanMs: number } {
  const oturum = Boolean(cerez[CEREZ.yenileme]);
  const son = sonEtkinlik(cerez[CEREZ.etkin], a.anahtar.etkinlik);
  const simdi = Date.now();
  const kilitli = oturum && kilitliMi(son, simdi, a.kilitMs);
  return { oturum, kilitli, kalanMs: oturum && !kilitli ? Math.max(0, a.kilitMs - (simdi - son!)) : 0 };
}

/**
 * Hafif etkinlik bildirimi: kullanıcı okuyup kaydırıyor ama istek gitmiyorsa istemci en çok dakikada bir gönderir.
 * Backend'e gitmez. Kilit önce çerezden denetlenir; süresi geçmiş kilit bildirimle açılmaz.
 */
function etkinlikBildirimi(istek: Request, cerez: Record<string, string>, c: Cerezler, a: Ayarlar): Response {
  if (!cerez[CEREZ.yenileme]) {
    c.oturumuTemizle();
    return c.yanit(OTURUM_BITTI());
  }
  const simdi = Date.now();
  const son = sonEtkinlik(cerez[CEREZ.etkin], a.anahtar.etkinlik);
  if (kilitliMi(son, simdi, a.kilitMs)) {
    c.sil(CEREZ.erisim);
    return c.yanit(KILITLI());
  }
  const kayan = kaydir(son!, istek.headers.get(ETKINLIK_BASLIGI), simdi, a.kilitMs);
  if (kayan !== null) c.etkin(kayan);
  const yeniSon = kayan ?? son!;
  return c.yanit(JSON_YANIT(200, { oturum: true, kilitli: false, kalanMs: Math.max(0, a.kilitMs - (simdi - yeniSon)) }));
}

async function cikis(cerez: Record<string, string>, c: Cerezler): Promise<Response> {
  const rt = cerez[CEREZ.yenileme];
  if (rt) {
    // Süren yenileme/kilit açma bitsin; hemen ardından (araya await girmeden) zincir iptal: 30 sn kayıtları
    // silinir, süren istekler çerez yazamaz, BFF bu token'ları bir daha kullanmaz.
    const g = await bekleVeGuncel(rt);
    iptalEt(rt);
    iptalEt(g.rt);
    // Backend'de de oturumu kapat. Zincir artık yalnız bu işlemde; access yoksa ya da reddedilirse son token'la
    // bir kez yenilenir (iptal edilmiş zincirde başka kullanıcı yok, eski token ikinci kez gitmez).
    const erisim = g.tokenlar?.erisim ?? cerez[CEREZ.erisim];
    const r = erisim ? await arkayaGonder("POST", "/auth/logout", { erisim }) : null;
    if (!r || (r.durum === 401 && !kodu(r.govde))) {
      const s = await tokenIste("/auth/refresh", { refreshToken: g.rt });
      if (s.tur === "tamam") await arkayaGonder("POST", "/auth/logout", { erisim: s.tokenlar.erisim });
    }
  }
  c.oturumuTemizle();
  c.sil(CEREZ.akis);
  // Bekleyen banka bağlantısı ve dönüşü de biter (oturumun kendiliğinden bitmesinde silinmez: girişten sonra sürer).
  c.sil(CEREZ.riza);
  c.sil(CEREZ.gkd);
  return c.yanit(BOS());
}

export async function kimlikIslemi(istek: Request): Promise<Response> {
  const a: Ayarlar = ayarlar();
  const c = new Cerezler(a);
  // Ham adresten: kodlanmış yol (%2f…) normalize edilip geçirilmez.
  const islem = apiYolu(istek.url, "/api/auth")?.slice(1) ?? "";
  const cerez = cerezleriOku(istek);

  if (istek.method === "GET" && islem === "durum") return c.yanit(JSON_YANIT(200, durumYaniti(cerez, a)));
  if (istek.method !== "POST" || !ISLEMLER.has(islem)) return c.yanit(BULUNAMADI());
  if (!kokenUygun(istek, a)) return c.yanit(KOKEN_RED());

  if (islem === "logout") return cikis(cerez, c);
  if (islem === "etkin") return etkinlikBildirimi(istek, cerez, c, a);
  if (islem === "temizle") {
    // Oturum bitti yanıtından sonra istemci çağırır: çerezdeki zincir BFF'de iptal edildiyse (çıkış/yeni giriş başka
    // yanıtta kaybolduysa) çerezler burada silinir; yoksa /giris ↔ / arasında döngü olurdu. Geçerli zincire dokunmaz.
    const rt = cerez[CEREZ.yenileme];
    if (rt && (iptalMi(rt) || oluMu(rt))) c.oturumuTemizle();
    return c.yanit(BOS());
  }

  const g = await jsonGovde(istek);
  if (!g) return c.yanit(problem(400, "invalid_body", "İstek gövdesi okunamadı."));
  const akis = akisCoz(cerez[CEREZ.akis], a.anahtar.akis);
  const bilet = cerez[CEREZ.bilet];

  switch (islem) {
    case "otp": {
      // Yeni akış (telefon verildi) ya da aynı numaraya yeniden gönderim (telefon yok, akıştan).
      let telefon: string;
      let amac: AkisAmaci;
      let donus: string | undefined;
      let oturum: OturumluIstek | null = null;
      const bitir = (r: ArkaYanit) => (oturum ? oturum.yanit(r) : c.yanit(r));
      const yeniden = typeof g.phone !== "string" && g.amac !== "tckn";
      if (g.amac === "tckn") {
        // Kimlik numarası düzeltme (oturum açık): numara istemciden alınmaz, oturumdaki kullanıcının (/me).
        const o = OturumluIstek.ac(istek, c, a);
        if (!(o instanceof OturumluIstek)) return c.yanit(o);
        oturum = o;
        const me = await o.gonder("GET", "/me", { etiket: "/me" });
        if (me.durum !== 200) return o.yanit(me);
        let p = "";
        try {
          p = metin((JSON.parse(me.govde) as { phone?: unknown }).phone);
        } catch {
          // aşağıda
        }
        if (!p) return o.yanit(ULASILAMADI());
        amac = "tckn";
        telefon = p;
      } else if (!yeniden) {
        amac = g.amac === "sifirla" ? "sifirla" : "giris";
        telefon = telefonuNormallestir(metin(g.phone)) ?? metin(g.phone);
        donus = guvenliDonus(metin(g.donus)) ?? undefined;
      } else if (akis) {
        ({ telefon, amac, donus } = akis);
      } else return bitir(AKIS_BITTI());

      const simdi = Date.now();
      const yanitla = (x: Akis) =>
        bitir(
          JSON_YANIT(200, {
            kodBitis: new Date(x.kodBitis).toISOString(),
            yenidenGonderim: new Date(x.gonderim + YENIDEN_GONDERME_MS).toISOString(),
            // İstemci saatinden bağımsız geri sayım için kalan süreler (sunucu saatine göre).
            kodKalanMs: Math.max(0, x.kodBitis - simdi),
            yenidenMs: Math.max(0, x.gonderim + YENIDEN_GONDERME_MS - simdi),
            telefon: telefonuMaskele(x.telefon),
            sonraki: ADIM_YOLU[x.amac].kod,
          }),
        );
      // "Numarayı değiştir"den aynı numarayla 60 sn içinde dönüldü: gönderilmiş kod hâlâ geçerli, yeni SMS yok.
      if (
        !yeniden &&
        akis &&
        akis.telefon === telefon &&
        !akis.dogrulama &&
        akis.kodBitis > simdi &&
        simdi - akis.gonderim < YENIDEN_GONDERME_MS
      ) {
        const x: Akis = { ...akis, amac, donus };
        akisYaz(c, a, x);
        return yanitla(x);
      }

      const r = await arkayaGonder("POST", "/auth/otp", { govde: JSON.stringify({ phone: telefon }), icerik: "application/json" });
      if (!r) return bitir(ULASILAMADI());
      if (r.durum !== 200) return bitir(r);
      const j = JSON.parse(r.govde) as { challengeId: string; expiresAt: string };
      const x: Akis = { amac, telefon, challengeId: j.challengeId, kodBitis: Date.parse(j.expiresAt), gonderim: simdi, donus };
      akisYaz(c, a, x);
      c.sil(CEREZ.bilet);
      return yanitla(x);
    }
    case "otp/verify": {
      if (!akis) return c.yanit(AKIS_BITTI());
      const code = metin(g.code).replace(/\s/g, "");
      const r = await arkayaGonder("POST", "/auth/otp/verify", {
        govde: JSON.stringify({ phone: akis.telefon, challengeId: akis.challengeId, code }),
        icerik: "application/json",
      });
      if (!r) return c.yanit(ULASILAMADI());
      if (r.durum !== 200) return c.yanit(r);
      const j = JSON.parse(r.govde) as { verificationToken: string; expiresAt: string; registered: boolean };
      const biletBitis = Date.parse(j.expiresAt);
      c.yaz(CEREZ.bilet, j.verificationToken, Math.min(600, (biletBitis - Date.now()) / 1000));
      const yeni: Akis = { ...akis, dogrulama: { kayitli: j.registered, biletBitis } };
      akisYaz(c, a, yeni);
      return c.yanit(
        JSON_YANIT(200, {
          registered: j.registered,
          sonraki: ADIM_YOLU[yeni.amac][adim(yeni, true, Date.now()).adim],
        }),
      );
    }
    case "register":
    case "login":
    case "pin/reset": {
      // Akış ve bilet şart: numara yalnız akıştan (istemcinin gönderdiği yok sayılır). Kimlik düzeltme akışının
      // bileti giriş için kullanılmaz.
      if (!akis?.dogrulama || akis.amac === "tckn" || !bilet || akis.dogrulama.biletBitis <= Date.now())
        return c.yanit(AKIS_BITTI());
      const deviceId = cihazKimligi(cerez, c);
      const ortak = { phone: akis.telefon, deviceId, platform: "web", verificationToken: bilet };
      const govde =
        islem === "register"
          ? { ...ortak, fullName: metin(g.fullName).trim(), pin: metin(g.pin) }
          : islem === "login"
            ? { ...ortak, pin: metin(g.pin) }
            : { ...ortak, newPin: metin(g.newPin) };
      const s = await tokenIste(`/auth/${islem}`, govde);
      if (s.tur === "red") {
        // Numaranın kaydı akıştakinden farklı çıktı: aynı biletle doğru adıma geçilir.
        const k = kodu(s.yanit.govde);
        if (k === "phone_already_registered" || k === "user_not_found")
          akisYaz(c, a, { ...akis, dogrulama: { ...akis.dogrulama, kayitli: k === "phone_already_registered" } });
      }
      const ad =
        s.tur !== "tamam" ? null : islem === "register" ? metin(g.fullName).trim() : await adGetir(s.tokenlar.erisim);
      // Kayıttan sonra banka bağlama (atlanabilir); giriş ve sıfırlamada istenen sayfa.
      return oturumAcildi(s, c, cerez[CEREZ.yenileme], true, ad, islem === "register" ? "/banka?ilk=1" : (akis.donus ?? "/"));
    }
    case "unlock": {
      const rt = cerez[CEREZ.yenileme];
      const deviceId = cerez[CEREZ.cihaz];
      if (!rt || !deviceId) {
        c.oturumuTemizle();
        return c.yanit(OTURUM_BITTI());
      }
      return oturumAcildi(await kilidiAc(rt, metin(g.pin), deviceId), c, rt, false, null, guvenliDonus(metin(g.donus)) ?? "/");
    }
  }
  return c.yanit(BULUNAMADI());
}
