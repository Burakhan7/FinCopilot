import "server-only";
import { arkayaGonder } from "./arka";
import { ayarlar } from "./ayarlar";
import { CEREZ, cerezleriOku } from "./cerezler";
import { OturumluIstek } from "./oturumlu";
import { apiYolu, kuralBul } from "./yollar";
import { BULUNAMADI, Cerezler, KOKEN_RED, ULASILAMADI, guvenliYontem, kokenUygun, problem } from "./yanit";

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
 * /api/* → .NET API. Yalnız açık listedeki yöntem + yol. Oturum, token yenileme ve kilit: oturumlu.ts.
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

  const o = OturumluIstek.ac(istek, c, a);
  if (!(o instanceof OturumluIstek)) return c.yanit(o);

  if (kural.bilet) {
    const yeni = bileteEkle(govde, cerezleriOku(istek)[CEREZ.bilet]);
    if (yeni === null) return c.yanit(problem(400, "invalid_body", "İstek gövdesi okunamadı."));
    govde = yeni;
  }

  const r = await o.gonder(istek.method, hedef, { govde, icerik, etiket: kural.sablon });
  if (kural.bilet && r.durum < 300) {
    // Bilet tek kullanımlık; kimlik düzeltme akışı da biter.
    c.sil(CEREZ.bilet);
    c.sil(CEREZ.akis);
  }
  return o.yanit(r);
}
