// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { ETKINLIK_BASLIGI, etkinlikBildirimiAc, etkinlikKaydet, istemciOlustur, yonlendirmeAyarla } from "@/lib/api/istemci";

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

  it("etkin kullanıcı dakikada en çok bir hafif bildirim gönderir; kapalıyken (giriş ekranları) hiç", async () => {
    const cagri = vi.fn(async () => new Response(null, { status: 204 }));
    vi.stubGlobal("fetch", cagri);
    const t0 = 1_000_000;
    etkinlikKaydet(t0);
    expect(cagri).not.toHaveBeenCalled();
    etkinlikBildirimiAc(true);
    for (const t of [t0, t0 + 10_000, t0 + 59_000]) etkinlikKaydet(t);
    expect(cagri).toHaveBeenCalledTimes(1);
    etkinlikKaydet(t0 + 61_000);
    expect(cagri).toHaveBeenCalledTimes(2);
    const [adres, secenek] = cagri.mock.calls[0] as unknown as [string, RequestInit];
    expect(adres).toBe("/api/auth/etkin");
    expect(secenek.method).toBe("POST");
    etkinlikBildirimiAc(false);
    etkinlikKaydet(t0 + 200_000);
    expect(cagri).toHaveBeenCalledTimes(2);
    vi.unstubAllGlobals();
  });

  it("bildirim kilitli yanıt alırsa /kilit", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => problem(423, "locked")));
    etkinlikBildirimiAc(true);
    etkinlikKaydet(2_000_000);
    await vi.waitFor(() => expect(git).toHaveBeenCalledWith("/kilit"));
    etkinlikBildirimiAc(false);
    vi.unstubAllGlobals();
  });

  it("başlık son etkileşimden beri geçen süreyi taşır (saat değişiminden etkilenmeyen sayaçla), mutlak zamanı değil", async () => {
    let baslik: string | null = null;
    const api = istemciOlustur("http://localhost/api", async (g) => {
      baslik = (g as Request).headers.get(ETKINLIK_BASLIGI);
      return new Response("{}", { status: 200, headers: { "content-type": "application/json" } });
    });
    expect(ETKINLIK_BASLIGI).toBe("x-fc-etkinlik-once");
    const sayac = vi.spyOn(performance, "now").mockReturnValue(50_000);
    etkinlikKaydet();
    sayac.mockReturnValue(57_250);
    // Sistem saati 6 dk geri alınsa da sonuç aynı: sayaç Date.now'a bakmaz.
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(Date.now() - 6 * 60_000);
    await api.GET("/me");
    vi.useRealTimers();
    expect(baslik).toBe("7250");
    sayac.mockRestore();
  });
});
