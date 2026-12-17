using FinCopilot.Domain.Consents;

namespace FinCopilot.Application.Sync;

/// <summary>
/// Kart hareketlerinde hangi <c>donemDegeri</c>'lerin çekileceği (ÖHVPS v2.0.0 Tablo 24). Kart hareketinde tarih aralığı
/// yok; geçmiş, dönem sayısıyla sınırlı.
/// <list type="bullet">
/// <item>Kredi kartı: 0 (dönem içi), 99 (provizyon), sonra -1, -2… (yeniden eskiye, <c>history</c> kadar). Zamanlı senkronda
/// -1 de çekilir: kesim iki senkron arasına düşerse dönem içinden ekstreye geçen hareket kaçmasın.</item>
/// <item>Banka kartı: her zaman 0 (bu ay) ve -1 (önceki ay); spesifikasyon başka değer tanımlamıyor.</item>
/// <item>1…18 (taksit) çekilmez (D7): gelecek taksitler 08'in <c>donemTaksitTutarBilgisi</c>'nden.</item>
/// </list>
/// </summary>
public static class CardPeriods
{
    public const int Provision = 99;
    public const int MaxHistory = 12;

    public static IReadOnlyList<int> For(string kartTipi, int history) => kartTipi switch
    {
        "B" => [0, -1],
        _ => [0, Provision, .. Enumerable.Range(1, Math.Clamp(history, 1, MaxHistory)).Select(k => -k)],
    };

    /// <summary>
    /// Kaç geçmiş ekstre: ilk yüklemede (ya da hiç başarılı senkron yoksa) 12; kullanıcı yenilemesinde son senkrondan
    /// bu yana geçen süreyi kapsayacak kadar (30 günde bir dönem, +1 güvenlik payı); zamanlı senkronda 1.
    /// </summary>
    public static int HistoryFor(string kind, DateTimeOffset now, DateTimeOffset? resumeFrom) => kind switch
    {
        SyncKind.Backfill => MaxHistory,
        SyncKind.UserRefresh when resumeFrom is null => MaxHistory,
        SyncKind.UserRefresh => Math.Clamp((int)Math.Ceiling((now - resumeFrom!.Value).TotalDays / 30) + 1, 1, MaxHistory),
        _ => 1,
    };
}
