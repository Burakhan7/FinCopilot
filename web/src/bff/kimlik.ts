import "server-only";
import { randomUUID } from "node:crypto";
import { type ArkaYanit, type Sonuc, arkayaGonder, kodu, tokenIste } from "./arka";
import { type Ayarlar, ayarlar } from "./ayarlar";
import { CEREZ, CIHAZ_OMRU_SN, cerezleriOku } from "./cerezler";
import { ETKINLIK_BASLIGI, kaydir, kilitliMi, sonEtkinlik } from "./kilit";
import { bekleVeGuncel, iptalEt, iptalMi, kilidiAc } from "./oturum";
import { apiYolu } from "./yollar";
import { BULUNAMADI, Cerezler, KILITLI, KOKEN_RED, OTURUM_BITTI, ULASILAMADI, kokenUygun, problem } from "./yanit";

/**
 * /api/auth/* : token ve bilet veren uçlar. Token'lar ve SMS bileti yanıt gövdesinden çıkarılıp httpOnly
 * çereze yazılır; tarayıcıya yalnız sonuç döner. Cihaz kimliği ve platform ("web") BFF'den eklenir.
 * /auth/refresh dışarı açık değil (yalnız BFF içinden).
 */
const ISLEMLER = new Set(["otp", "otp/verify", "register", "login", "unlock", "pin/reset", "logout", "etkin"]);

type Govde = Record<string, unknown>;

async function jsonGovde(istek: Request): Promise<Govde | null> {
  try {
    const j: unknown = JSON.parse((await istek.text()) || "{}");
    return j && typeof j === "object" && !Array.isArray(j) ? (j as Govde) : null;
  } catch {
    return null;
  }
}

/** İstemcinin gönderemeyeceği alanlar (BFF ekler). */
function ayikla(g: Govde): Govde {
  const { verificationToken: _b, deviceId: _c, platform: _p, refreshToken: _r, ...kalan } = g;
  void _b;
  void _c;
  void _p;
  void _r;
  return kalan;
}

const TAMAM = (): ArkaYanit => ({
  durum: 200,
  govde: JSON.stringify({ ok: true }),
  icerik: "application/json; charset=utf-8",
});

function cihazKimligi(cerez: Record<string, string>, c: Cerezler): string {
  const var_ = cerez[CEREZ.cihaz];
  if (var_ && /^[0-9a-f-]{36}$/.test(var_)) return var_;
  const yeni = randomUUID();
  c.yaz(CEREZ.cihaz, yeni, CIHAZ_OMRU_SN);
  return yeni;
}

/** Oturum açan uçların ortak sonu (kayıt, giriş, PIN sıfırlama, kilit açma). */
function oturumAcildi(s: Sonuc, c: Cerezler, eskiRt: string | undefined, yeniGiris: boolean): Response {
  if (s.tur === "tamam") {
    // Yeni oturum: eski zincir BFF'de de biter, süren eski istekler çerez yazamaz.
    if (yeniGiris && eskiRt) iptalEt(eskiRt);
    c.tokenlar(s.tokenlar);
    c.etkin(Date.now());
    if (yeniGiris) c.sil(CEREZ.bilet);
    return c.yanit(TAMAM());
  }
  if (s.tur === "red") return c.yanit(s.yanit);
  if (s.tur === "gecersiz") {
    if (!eskiRt || !iptalMi(eskiRt)) c.oturumuTemizle();
    return c.yanit(OTURUM_BITTI());
  }
  return c.yanit(ULASILAMADI());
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
  const son = sonEtkinlik(cerez[CEREZ.etkin], a.gizli);
  if (kilitliMi(son, simdi, a.kilitMs)) {
    c.sil(CEREZ.erisim);
    return c.yanit(KILITLI());
  }
  const kayan = kaydir(son!, istek.headers.get(ETKINLIK_BASLIGI), simdi, a.kilitMs);
  if (kayan !== null) c.etkin(kayan);
  return c.yanit({ durum: 204, govde: "", icerik: null });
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
  return c.yanit({ durum: 204, govde: "", icerik: null });
}

export async function kimlikIslemi(istek: Request): Promise<Response> {
  const a: Ayarlar = ayarlar();
  const c = new Cerezler(a);
  // Ham adresten: kodlanmış yol (%2f…) normalize edilip geçirilmez.
  const islem = apiYolu(istek.url, "/api/auth")?.slice(1) ?? "";
  const cerez = cerezleriOku(istek);

  if (istek.method === "GET" && islem === "durum") {
    // Oturum var mı, kilitli mi (W1'de giriş/kilit yönlendirmesi için). Backend'e gitmez.
    const oturum = Boolean(cerez[CEREZ.yenileme]);
    const kilitli = kilitliMi(sonEtkinlik(cerez[CEREZ.etkin], a.gizli), Date.now(), a.kilitMs);
    return c.yanit({ durum: 200, govde: JSON.stringify({ oturum, kilitli: oturum && kilitli }), icerik: "application/json" });
  }
  if (istek.method !== "POST" || !ISLEMLER.has(islem)) return c.yanit(BULUNAMADI());
  if (!kokenUygun(istek, a)) return c.yanit(KOKEN_RED());

  if (islem === "logout") return cikis(cerez, c);
  if (islem === "etkin") return etkinlikBildirimi(istek, cerez, c, a);

  const g = await jsonGovde(istek);
  if (!g) return c.yanit(problem(400, "invalid_body", "İstek gövdesi okunamadı."));
  const temiz = ayikla(g);

  switch (islem) {
    case "otp": {
      const r = await arkayaGonder("POST", "/auth/otp", { govde: JSON.stringify(temiz), icerik: "application/json" });
      return c.yanit(r ?? ULASILAMADI());
    }
    case "otp/verify": {
      const r = await arkayaGonder("POST", "/auth/otp/verify", { govde: JSON.stringify(temiz), icerik: "application/json" });
      if (!r) return c.yanit(ULASILAMADI());
      if (r.durum !== 200) return c.yanit(r);
      const j = JSON.parse(r.govde) as { verificationToken: string; expiresAt: string; registered: boolean };
      const omur = Math.min(600, (Date.parse(j.expiresAt) - Date.now()) / 1000);
      c.yaz(CEREZ.bilet, j.verificationToken, omur);
      return c.yanit({
        durum: 200,
        govde: JSON.stringify({ expiresAt: j.expiresAt, registered: j.registered }),
        icerik: "application/json; charset=utf-8",
      });
    }
    case "register":
    case "login":
    case "pin/reset": {
      const bilet = cerez[CEREZ.bilet];
      if (islem === "pin/reset" && !bilet)
        return c.yanit(problem(400, "verification_required", "Önce SMS kodunu doğrula."));
      const deviceId = cihazKimligi(cerez, c);
      const s = await tokenIste(`/auth/${islem}`, {
        ...temiz,
        deviceId,
        platform: "web",
        ...(bilet ? { verificationToken: bilet } : {}),
      });
      return oturumAcildi(s, c, cerez[CEREZ.yenileme], true);
    }
    case "unlock": {
      const rt = cerez[CEREZ.yenileme];
      const deviceId = cerez[CEREZ.cihaz];
      if (!rt || !deviceId) {
        c.oturumuTemizle();
        return c.yanit(OTURUM_BITTI());
      }
      const pin = typeof temiz.pin === "string" ? temiz.pin : "";
      return oturumAcildi(await kilidiAc(rt, pin, deviceId), c, rt, false);
    }
  }
  return c.yanit(BULUNAMADI());
}
