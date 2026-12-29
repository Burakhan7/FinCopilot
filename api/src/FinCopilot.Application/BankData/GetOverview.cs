using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Forecast;
using FinCopilot.Application.Rules;
using Microsoft.Extensions.Options;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.BankData;

/// <param name="Total">Hesapların son bakiyelerinin toplamı (KMH'deki eksi bakiyeler dahil, net).</param>
public sealed record CashTotalDto(string ParaBirimi, decimal Total);

public sealed record UpcomingPaymentDto(
    string BankName,
    string CardName,
    string? SonNo,
    DateOnly DueDate,
    decimal PeriodDebt,
    decimal MinPayment);

/// <param name="Direction">B: çıkış/harcama, A: giriş/iade.</param>
/// <param name="Source">"account" veya "card".</param>
/// <param name="Amount">Taksitli alışverişte o dönemin taksiti (harcamaya giren tutar).</param>
/// <param name="InstallmentNo">Taksitli alışverişte bilgi: "3/6 taksit" (<c>taksitDonemi</c>/<c>toplamTaksitSayisi</c>)
/// ve toplam tutar (<c>toplamTaksitTutari</c>).</param>
public sealed record RecentTransactionDto(
    DateTimeOffset OccurredAt,
    string Description,
    decimal Amount,
    string Currency,
    string Direction,
    string Source,
    string BankName,
    string SourceName,
    int? InstallmentNo = null,
    int? InstallmentCount = null,
    decimal? InstallmentTotal = null);

/// <param name="Cash">Para birimi bazında (döviz kuru kaynağı henüz yok; TL'ye çevrilmez).</param>
/// <param name="CardDebt">Sanal olmayan kredi kartlarında kalan ekstre borcu + yeni dönem harcaması (bekleyenler dahil); gelecek
/// dönem taksitleri hariç (Kartlar ekranındaki değerlerin toplamı).</param>
/// <param name="CardFutureInstallments">Kart borcuna girmeyen gelecek dönem taksitleri (taksit takviminde); yoksa 0.</param>
public sealed record OverviewDto(
    int ConnectedBanks,
    IReadOnlyList<CashTotalDto> Cash,
    decimal KmhUsed,
    decimal CardDebt,
    IReadOnlyList<UpcomingPaymentDto> UpcomingPayments,
    IReadOnlyList<RecentTransactionDto> RecentTransactions,
    DailyLimitDto? DailyLimit = null,
    decimal CardFutureInstallments = 0);

/// <summary>Günlük harcama limiti (İP5-5, <c>GET /safe-to-spend</c>'in özeti); TL hesap yoksa null.</summary>
public sealed record DailyLimitDto(decimal DailyLimit, decimal SpentToday, decimal RemainingToday, DateOnly Until, decimal Deficit, string Explanation);

/// <summary>
/// Ana sayfa özeti; docs/backend-fonksiyon-listesi.md get_financial_overview'ın ilk alt kümesi
/// (net varlık, kullanılabilir limit ve kur dönüşümü Faz 4'te).
/// </summary>
public sealed record GetOverviewQuery(Guid UserId, int RecentCount = 10) : IRequest<OverviewDto>;

public sealed class GetOverviewHandler(
    IAppDbContext db, TimeProvider clock, IFinancialParameterProvider parameters, IOptions<CardsOptions> cards, IOptions<ForecastOptions> forecast)
    : IRequestHandler<GetOverviewQuery, OverviewDto>
{
    public async Task<OverviewDto> Handle(GetOverviewQuery request, CancellationToken ct)
    {
        var accounts = db.Accounts.AsNoTracking().Where(a => a.UserId == request.UserId && a.IsActive);
        // Sanal kart (altKartTipi S) asıl kartın limitini ve borcunu paylaşabilir: toplamlara ve yaklaşan ödemelere girmez (S39).
        var creditCards = db.Cards.AsNoTracking().Where(c => c.UserId == request.UserId && c.IsActive && c.KartTipi == "K" && c.AltKartTipi != "S");

        var connectedBanks = await accounts.Select(a => a.ConsentId)
            .Union(db.Cards.Where(c => c.UserId == request.UserId && c.IsActive).Select(c => c.ConsentId))
            .CountAsync(ct);

        var balances = await accounts
            .Select(a => db.BalanceSnapshots.Where(s => s.AccountId == a.Id).OrderByDescending(s => s.BkyZmn).FirstOrDefault())
            .Where(s => s != null)
            .Select(s => new { s!.ParaBirimi, s.BkyTtr, s.KulKrdTtr })
            .ToListAsync(ct);

        var statements = await (
            from c in creditCards
            join b in db.Banks on c.HhsKod equals b.HhsKod
            let s = db.CardStatements.Where(x => x.CardId == c.Id).OrderByDescending(x => x.StatementDate).FirstOrDefault()
            where s != null
            select new { BankName = b.Name, c.UrunAdi, c.SonNo, s!.DueDate, s.PeriodDebt, s.MinPayment, s.UsedLimit })
            .ToListAsync(ct);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TurkeyTime.Offset).DateTime);
        var (cardDebt, futureInstallments) = await CardDebtAsync(request.UserId, ct);

        return new OverviewDto(
            connectedBanks,
            balances.GroupBy(b => b.ParaBirimi)
                .Select(g => new CashTotalDto(g.Key, g.Sum(b => b.BkyTtr)))
                .OrderBy(c => c.ParaBirimi == "TRY" ? 0 : 1).ThenBy(c => c.ParaBirimi)
                .ToList(),
            balances.Sum(b => b.KulKrdTtr ?? 0),
            cardDebt,
            statements.Where(s => s.DueDate >= today && s.PeriodDebt > 0)
                .OrderBy(s => s.DueDate)
                .Select(s => new UpcomingPaymentDto(s.BankName, s.UrunAdi ?? "Kredi kartı", s.SonNo, s.DueDate, s.PeriodDebt, s.MinPayment))
                .ToList(),
            await RecentAsync(request.UserId, request.RecentCount, ct),
            await DailyLimitAsync(request.UserId, ct),
            futureInstallments);
    }

    /// <summary>
    /// Kart borcu = sanal olmayan kredi kartlarında kalan ekstre borcu + açık dönemin bilinen borcu (bekleyenler dahil); Kartlar
    /// ekranının kart başına gösterdiği iki değerle aynı kaynak (<see cref="CardStates"/>). Gelecek dönem taksitleri ayrı
    /// (nakit akışı tahminiyle aynı tanım). Ek kart (E) toplamda: limit/borç paylaşımı spesifikasyonda yazmıyor (doğrulanmalı).
    /// </summary>
    private async Task<(decimal Debt, decimal FutureInstallments)> CardDebtAsync(Guid userId, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(userId, today, ct);
        var states = (await CardStates.LoadAsync(db, userId, today, p, ct)).Where(s => !s.IsVirtual).ToList();
        if (states.Count == 0) return (0, 0);
        var ids = states.Select(s => s.Card.Id).ToList();
        var bank = (await db.CardInstallmentSchedules.AsNoTracking().Where(x => ids.Contains(x.CardId) && x.DonemDegeri >= 1)
                .Select(x => new { x.CardId, x.DonemDegeri, x.Amount }).ToListAsync(ct))
            .GroupBy(x => x.CardId).ToDictionary(g => g.Key, g => g.GroupBy(x => x.DonemDegeri).ToDictionary(k => k.Key, k => k.Sum(x => x.Amount)));
        var map = await Obligations.InstallmentMap.LoadAsync(db, states, ct);
        return (states.Sum(s => s.RemainingDebt + s.OpenKnown),
            states.Sum(s => map.FuturePeriods(s.Card.Id, bank.GetValueOrDefault(s.Card.Id)).Values.Sum()));
    }

    private async Task<DailyLimitDto?> DailyLimitAsync(Guid userId, CancellationToken ct)
    {
        var today = CashflowData.Today(clock);
        var p = await parameters.GetForUserAsync(userId, today, ct);
        var c = await CashflowData.LoadAsync(db, userId, today, p, cards.Value, forecast.Value, ct);
        if (c.Accounts.Count == 0) return null;
        var s = c.SafeToSpend();
        return new DailyLimitDto(s.DailyLimit, s.SpentToday, s.RemainingToday, s.Until, s.Deficit, s.Explanation);
    }

    /// <summary>Hesap ve kredi kartı hareketleri birlikte, en yeniden eskiye (banka kartı harcamaları hesap hareketinde).</summary>
    private async Task<IReadOnlyList<RecentTransactionDto>> RecentAsync(Guid userId, int count, CancellationToken ct)
    {
        var fromAccounts = await (
            from t in SpendingScope.AccountRows(db, userId).AsNoTracking()
            join a in db.Accounts on t.AccountId equals a.Id
            join b in db.Banks on a.HhsKod equals b.HhsKod
            orderby t.OccurredAt descending
            // Banka kartı harcamasında işyeri adı (09 ya da ayrıştırıcı), bankanın uzun metni yerine.
            select new RecentTransactionDto(t.OccurredAt, t.MerchantNameClean ?? t.DescriptionRaw ?? t.IslTur ?? "İşlem", t.Amount, t.Currency, t.Direction,
                "account", b.Name, a.KisaAd ?? a.UrunAdi ?? "Hesap"))
            .Take(count).ToListAsync(ct);

        var fromCards = await (
            // Banka kartı harcaması hesap hareketinde zaten var (2b); 09 satırı ikinci kez gösterilmez.
            from m in SpendingScope.CardRows(db, userId).AsNoTracking()
            join c in db.Cards on m.CardId equals c.Id
            join b in db.Banks on c.HhsKod equals b.HhsKod
            orderby m.OccurredAt descending
            select new RecentTransactionDto(m.OccurredAt, m.DescriptionRaw ?? "Kart harcaması", m.Amount, m.Currency, m.Direction,
                "card", b.Name, c.UrunAdi ?? "Kart",
                m.InstallmentCount > 1 ? m.InstallmentPeriod ?? 1 : null,
                m.InstallmentCount > 1 ? m.InstallmentCount : null,
                m.InstallmentCount > 1 ? m.TotalInstallmentAmount : null))
            .Take(count).ToListAsync(ct);

        return fromAccounts.Concat(fromCards).OrderByDescending(t => t.OccurredAt).Take(count).ToList();
    }
}
