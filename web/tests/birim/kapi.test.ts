import { beforeEach, describe, expect, it } from "vitest";
import { ayarlar } from "@/bff/ayarlar";
import { kapiKarari, oturumHali, sayfaTuru } from "@/bff/kapi";
import { etkinlikDegeri } from "@/bff/kilit";
import { durumuSifirla, iptalEt, oluIsaretle } from "@/bff/oturum";

const cerezler = (o: Record<string, string>) => ({ get: (ad: string) => (ad in o ? { value: o[ad]! } : undefined) });

describe("sayfa kapısı", () => {
  beforeEach(() => durumuSifirla());

  it("sayfa türleri: /pin-sifirla ve /stil serbest", () => {
    expect(sayfaTuru("/")).toBe("uygulama");
    expect(sayfaTuru("/hesap")).toBe("uygulama");
    expect(sayfaTuru("/giris")).toBe("giris");
    expect(sayfaTuru("/giris/kod")).toBe("giris");
    expect(sayfaTuru("/girisx")).toBe("uygulama");
    expect(sayfaTuru("/kilit")).toBe("kilit");
    expect(sayfaTuru("/pin-sifirla/yeni")).toBe("serbest");
    expect(sayfaTuru("/stil")).toBe("serbest");
  });

  it.each([
    ["/kartlar", "yok", null, "/giris?donus=%2Fkartlar"],
    ["/", "yok", null, "/giris"],
    ["/kartlar", "kilitli", null, "/kilit?donus=%2Fkartlar"],
    ["/kartlar", "acik", null, null],
    ["/giris", "acik", "/plan", "/plan"],
    ["/giris/pin", "acik", "//kotu.example", "/"],
    ["/giris", "kilitli", "/plan", "/kilit?donus=%2Fplan"],
    ["/giris/telefon", "yok", null, null],
    ["/kilit", "yok", "/plan", "/giris?donus=%2Fplan"],
    ["/kilit", "acik", "%2F%2Fkotu.example", "/"],
    ["/kilit", "kilitli", null, null],
    ["/pin-sifirla", "kilitli", null, null],
    ["/pin-sifirla/kod", "acik", null, null],
    ["/pin-sifirla/yeni", "yok", null, null],
  ] as const)("%s (%s, dönüş %s) → %s", (yol, hal, donus, hedef) => {
    expect(kapiKarari(yol, hal, donus)).toBe(hedef);
  });

  it("oturum hali yalnız çerezden: rt yok, kilitli, açık; iptal edilmiş ya da ölü zincir oturum sayılmaz", () => {
    const a = ayarlar();
    const simdi = Date.now();
    const etkin = etkinlikDegeri(simdi - 1000, a.anahtar.etkinlik);
    expect(oturumHali(cerezler({}), a)).toEqual({ hal: "yok", olu: false });
    expect(oturumHali(cerezler({ fc_rt: "rt.1", fc_etkin: etkin }), a)).toEqual({ hal: "acik", olu: false });
    expect(oturumHali(cerezler({ fc_rt: "rt.1" }), a).hal).toBe("kilitli");
    expect(oturumHali(cerezler({ fc_rt: "rt.1", fc_etkin: etkinlikDegeri(simdi - 6 * 60_000, a.anahtar.etkinlik) }), a).hal).toBe(
      "kilitli",
    );
    // Başka anahtarla imzalanmış etkinlik geçmez.
    expect(oturumHali(cerezler({ fc_rt: "rt.1", fc_etkin: etkinlikDegeri(simdi, Buffer.alloc(32)) }), a).hal).toBe("kilitli");
    iptalEt("rt.1");
    expect(oturumHali(cerezler({ fc_rt: "rt.1", fc_etkin: etkin }), a)).toEqual({ hal: "yok", olu: true });
    oluIsaretle("rt.2");
    expect(oturumHali(cerezler({ fc_rt: "rt.2", fc_etkin: etkin }), a)).toEqual({ hal: "yok", olu: true });
  });
});
