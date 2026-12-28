/** Sayfa sorgu parametreleri (Next 16: Promise). */
export type Sorgu = Promise<Record<string, string | string[] | undefined>>;

export async function sorguDegeri(sorgu: Sorgu, ad: string): Promise<string | null> {
  const v = (await sorgu)[ad];
  return typeof v === "string" ? v : null;
}
