// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { Alan } from "@/components/Alan";
import { Dugme } from "@/components/Dugme";
import { seciliMi } from "@/components/Kabuk/MenuBaglantilari";
import { Yakinda } from "@/components/Yakinda";

afterEach(cleanup);

describe("bileşenler", () => {
  it("Yakında: içerik tıklanamaz ve ekran okuyucudan gizli, etiket görünür", () => {
    render(
      <Yakinda aciklama="Henüz değiştirilemiyor.">
        <button type="button">Kaydet</button>
      </Yakinda>,
    );
    const ic = screen.getByText("Kaydet", { selector: "button" }).parentElement!;
    expect(ic.hasAttribute("inert")).toBe(true);
    expect(ic.getAttribute("aria-hidden")).toBe("true");
    expect(screen.getByText("Yakında")).toBeTruthy();
  });

  it("Düğme: yükleniyorken pasif", () => {
    render(<Dugme yukleniyor>Kaydet</Dugme>);
    const d = screen.getByRole("button", { name: "Kaydet" }) as HTMLButtonElement;
    expect(d.disabled).toBe(true);
    expect(d.getAttribute("aria-busy")).toBe("true");
  });

  it("Alan: hata aria ile bağlı", () => {
    render(<Alan etiket="T.C. kimlik no" hata="11 haneli olmalı." />);
    const g = screen.getByLabelText("T.C. kimlik no");
    expect(g.getAttribute("aria-invalid")).toBe("true");
    expect(document.getElementById(g.getAttribute("aria-describedby")!)!.textContent).toBe("11 haneli olmalı.");
  });

  it("menü seçili sayfa", () => {
    expect(seciliMi("/", "/")).toBe(true);
    expect(seciliMi("/", "/kartlar")).toBe(false);
    expect(seciliMi("/kartlar", "/kartlar/ekstre")).toBe(true);
    expect(seciliMi("/plan", "/planlar")).toBe(false);
    expect(seciliMi("/", "/gunluk-limit")).toBe(true);
    expect(seciliMi("/", "/uyarilar")).toBe(true);
  });
});
