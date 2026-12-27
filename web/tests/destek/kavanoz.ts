/** Çerez kavanozu: tarayıcı gibi Set-Cookie uygular (Max-Age=0 siler). */
export class Kavanoz {
  readonly cerezler = new Map<string, string>();
  /** Gelen bütün Set-Cookie satırları (öznitelik denetimi için). */
  readonly satirlar: string[] = [];

  uygula(r: Response) {
    for (const satir of r.headers.getSetCookie()) {
      this.satirlar.push(satir);
      const [ilk, ...oz] = satir.split(";").map((p) => p.trim());
      const i = ilk!.indexOf("=");
      const ad = ilk!.slice(0, i);
      const deger = decodeURIComponent(ilk!.slice(i + 1));
      const omur = oz.find((o) => o.toLowerCase().startsWith("max-age="));
      if (omur && Number(omur.split("=")[1]) <= 0) this.cerezler.delete(ad);
      else this.cerezler.set(ad, deger);
    }
    return r;
  }

  baslik(): string {
    return [...this.cerezler].map(([a, d]) => `${a}=${encodeURIComponent(d)}`).join("; ");
  }

  kopya(): Kavanoz {
    const k = new Kavanoz();
    for (const [a, d] of this.cerezler) k.cerezler.set(a, d);
    return k;
  }
}

export const KOKEN = "http://localhost:3000";

export function istek(yol: string, k: Kavanoz, s: { yontem?: string; govde?: unknown; baslik?: Record<string, string>; koken?: string | null } = {}) {
  const yontem = s.yontem ?? "GET";
  const basliklar: Record<string, string> = { ...(s.baslik ?? {}) };
  const c = k.baslik();
  if (c) basliklar.cookie = c;
  if (yontem !== "GET" && s.koken !== null) basliklar.origin = s.koken ?? KOKEN;
  if (s.govde !== undefined) basliklar["content-type"] = "application/json";
  return new Request(`http://localhost:3000${yol}`, {
    method: yontem,
    headers: basliklar,
    body: s.govde === undefined ? undefined : JSON.stringify(s.govde),
  });
}
