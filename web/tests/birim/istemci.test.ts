// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ETKINLIK_BASLIGI, etkinlikKaydet, istemciOlustur, yonlendirmeAyarla } from "@/lib/api/istemci";

const problem = (durum: number, code: string) =>
  new Response(JSON.stringify({ status: durum, title: "x", code }), {
    status: durum,
    headers: { "content-type": "application/problem+json" },
  });

describe("istemci oturum yönlendirmesi", () => {
  let git: ReturnType<typeof vi.fn<(yol: string) => void>>;
  beforeEach(() => {
    git = vi.fn<(yol: string) => void>();
    yonlendirmeAyarla(git);
  });

  it("yenileme başarısız: 10 istek session_expired alır → tek kez /giris, döngü yok", async () => {
    const api = istemciOlustur("http://localhost/api", async () => problem(401, "session_expired"));
    await Promise.all(Array.from({ length: 10 }, () => api.GET("/me")));
    await api.GET("/me");
    expect(git).toHaveBeenCalledTimes(1);
    expect(git).toHaveBeenCalledWith("/giris");
  });

  it("kilitli: tek kez /kilit", async () => {
    const api = istemciOlustur("http://localhost/api", async () => problem(423, "locked"));
    await Promise.all(Array.from({ length: 5 }, () => api.GET("/overview")));
    expect(git).toHaveBeenCalledTimes(1);
    expect(git).toHaveBeenCalledWith("/kilit");
  });

  it("yanlış PIN, hesap kilidi ve kodlu 401 yönlendirmez; hata çağırana döner", async () => {
    const yanitlar = [problem(401, "invalid_pin"), problem(423, "account_locked"), problem(401, "user_not_found")];
    const api = istemciOlustur("http://localhost/api", async () => yanitlar.shift()!);
    const sonuc = await Promise.all([api.GET("/me"), api.GET("/me"), api.GET("/me")]);
    expect(git).not.toHaveBeenCalled();
    expect(sonuc.map((s) => (s.error as unknown as { code?: string }).code)).toEqual(["invalid_pin", "account_locked", "user_not_found"]);
  });

  it("zaten /giris'teyken yönlendirmez", async () => {
    window.history.pushState({}, "", "/giris");
    const api = istemciOlustur("http://localhost/api", async () => problem(401, "session_expired"));
    await api.GET("/me");
    expect(git).not.toHaveBeenCalled();
    window.history.pushState({}, "", "/");
  });

  it("son kullanıcı etkileşimi başlıkla gider", async () => {
    let baslik: string | null = null;
    const api = istemciOlustur("http://localhost/api", async (g) => {
      baslik = (g as Request).headers.get(ETKINLIK_BASLIGI);
      return new Response("{}", { status: 200, headers: { "content-type": "application/json" } });
    });
    etkinlikKaydet(1_700_000_000_000);
    await api.GET("/me");
    expect(baslik).toBe("1700000000000");
  });
});
