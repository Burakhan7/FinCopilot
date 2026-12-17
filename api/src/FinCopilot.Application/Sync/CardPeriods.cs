using FinCopilot.Domain.Consents;

namespace FinCopilot.Application.Sync;

/// <summary>
/// Kart hareketlerinde hangi <c>donemDegeri</c>'lerin çekileceği (ÖHVPS v2.0.0 Tablo 24). Kart hareketinde tarih aralığı
/// yok; geçmiş, dönem sayısıyla sınırlı.
/// <list type="bullet">
/// <item>Kredi kartı: 0 (dönem içi), 99 (provizyon), sonra -1, -2… (yeniden eskiye, <c>history</c> kadar). Zamanlı senkronda
/// -1 yalnız yeni kesimden sonraki ilk senkronda bir kez (D6): kesim iki senkron arasına düşerse ekstreye geçen hareket kaçmasın.</item>
/// <item>Banka kartı: 0 (bu ay) ve -1 (önceki ay; zamanlı senkronda ay dönünce bir kez); spesifikasyon başka değer tanımlamıyor.</item>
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
    /// bu yana geçen süreyi kapsayacak kadar (30 günde bir dönem, +1 güvenlik payı); zamanlı senkronda 1, ama -1 yalnız
    /// yeni kesimden sonra bir kez (D6).
    /// </summary>
    public static CardPlan PlanFor(string kind, DateTimeOffset now, DateTimeOffset? resumeFrom) => kind switch
    {
        SyncKind.Backfill => new(MaxHistory, false),
        SyncKind.UserRefresh when resumeFrom is null => new(MaxHistory, false),
        SyncKind.UserRefresh => new(Math.Clamp((int)Math.Ceiling((now - resumeFrom!.Value).TotalDays / 30) + 1, 1, MaxHistory), false),
        _ => new(1, true),
    };

    /// <summary>-1 çekilmeli mi: bilinen bir kapanmış dönem var ve en son çekilenden yeni.</summary>
    public static bool ShouldFetchLastClosed(DateOnly? lastFetched, DateOnly? expectedEnd) =>
        expectedEnd is { } end && (lastFetched is null || end > lastFetched);
}

/// <param name="History">Kaç geçmiş dönem (-1…-History).</param>
/// <param name="LastClosedOnce">true: -1 yalnız yeni kesimden sonra bir kez (zamanlı senkron).</param>
public sealed record CardPlan(int History, bool LastClosedOnce);
