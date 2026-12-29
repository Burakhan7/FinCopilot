using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Rules;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Recurring;

/// <param name="AutoDetected">Tespitten gelen, kullanıcı henüz onaylamamış (<c>suggested</c>): onay beklemeden tahmine girer;
/// mobil yalnız "otomatik bulundu" etiketi gösterir.</param>
/// <param name="InForecast">Nakit akışı tahminine giriyor mu (<see cref="RecurringForecast.Includes"/>; own_transfer'da karşı bacak bağlı
/// bir hesapta görünüyorsa girmez, D19).</param>
public sealed record RecurringItemDto(
    Guid Id, [property: ValuesFrom(typeof(RecurringTypes))] string Type, string Name, string Direction, decimal ExpectedAmount, decimal ForecastAmount, bool AmountVariable,
    decimal? PreviousAmount, DateTimeOffset? AmountChangedAt, bool PriceIncrease, int PeriodDays, int? DayOfMonth,
    DateOnly? NextExpectedDate, DateTimeOffset? LastSeenAt, int Occurrences,
    [property: ValuesFrom(typeof(RecurringStatus))] string Status, [property: ValuesFrom(typeof(RecurringActivity))] string Activity, bool AutoDetected,
    bool InForecast, Guid? MerchantId, bool AmountUserSet, bool NameUserSet, bool TypeUserSet)
{
    public static RecurringItemDto Of(RecurringItem r, bool bothLegsVisible = false) => new(
        r.Id, r.Type, r.Name, r.Direction, r.ExpectedAmount, RecurringForecast.AmountOf(r), r.AmountVariable, r.PreviousAmount,
        r.AmountChangedAt, r.PriceIncrease, r.PeriodDays, r.DayOfMonth, r.NextExpectedDate, r.LastSeenAt, r.Occurrences, r.Status,
        r.Activity, r.Status == RecurringStatus.Suggested, RecurringForecast.Includes(r) && !bothLegsVisible, r.MerchantId, r.AmountUserSet,
        r.NameUserSet, r.TypeUserSet);
}

/// <param name="IncludeRejected">Reddedilenler de gelsin.</param>
/// <param name="IncludeInactive">Bitmiş (inactive) kalemler de gelsin.</param>
public sealed record ListRecurringQuery(Guid UserId, bool IncludeRejected = false, bool IncludeInactive = false)
    : IRequest<IReadOnlyList<RecurringItemDto>>;

public sealed class ListRecurringHandler(IAppDbContext db) : IRequestHandler<ListRecurringQuery, IReadOnlyList<RecurringItemDto>>
{
    public async Task<IReadOnlyList<RecurringItemDto>> Handle(ListRecurringQuery r, CancellationToken ct)
    {
        var q = db.RecurringItems.AsNoTracking().Where(x => x.UserId == r.UserId);
        if (!r.IncludeRejected) q = q.Where(x => x.Status != RecurringStatus.Rejected);
        if (!r.IncludeInactive) q = q.Where(x => x.Activity != RecurringActivity.Inactive);
        var items = await q.ToListAsync(ct);
        var bothLegs = await OwnTransferLegs.BothLegsVisibleAsync(db, r.UserId, items, ct);
        return items.OrderBy(x => x.Direction == "A" ? 0 : 1).ThenByDescending(x => x.ExpectedAmount)
            .Select(x => RecurringItemDto.Of(x, bothLegs.Contains(x.Id))).ToList();
    }
}

/// <param name="Action">confirm / reject / restore (isteğe bağlı). restore: reddedilen kalem yeniden önerilen olur.</param>
public sealed record UpdateRecurringCommand(Guid UserId, Guid Id, string? Action = null, decimal? ExpectedAmount = null,
    string? Name = null, string? Type = null) : IRequest<RecurringItemDto>;

public sealed class UpdateRecurringValidator : AbstractValidator<UpdateRecurringCommand>
{
    public UpdateRecurringValidator()
    {
        RuleFor(x => x.Action).Must(a => a is null or "confirm" or "reject" or "restore").WithMessage("action confirm, reject ya da restore olmalı.");
        RuleFor(x => x.ExpectedAmount).GreaterThan(0).When(x => x.ExpectedAmount is not null);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128).When(x => x.Name is not null);
        RuleFor(x => x.Type).Must(t => t is null || RecurringTypes.All.Contains(t)).WithMessage("Bilinmeyen düzenli kalem tipi.");
        RuleFor(x => x).Must(x => x.Action is not null || x.ExpectedAmount is not null || x.Name is not null || x.Type is not null)
            .WithMessage("Değişecek bir alan yok.");
    }
}

/// <summary>
/// Onay/ret ve düzeltme (İP4-6). Ret: kalem tahminden çıkar, hareket bağları kalkar ve aynı anahtar + periyotla bir daha
/// önerilmez. Geri alma (restore, W7): yalnız reddedilen kalem; önerilen (suggested) olur, kategorizasyon işi istenir ve düzenli
/// kalem yazıcısı hareket bağlarını yeniden kurar. Düzeltilen alan kullanıcı değeri olarak işaretlenir, tespit ezmez; tutar
/// düzeltilmişse seviye değişimi çalışmaz.
/// </summary>
public sealed class UpdateRecurringHandler(IAppDbContext db, IOptions<RecurringOptions> options, IEnrichmentRequester enrichment)
    : IRequestHandler<UpdateRecurringCommand, RecurringItemDto>
{
    public async Task<RecurringItemDto> Handle(UpdateRecurringCommand r, CancellationToken ct)
    {
        var item = await db.RecurringItems.FirstOrDefaultAsync(x => x.Id == r.Id && x.UserId == r.UserId, ct)
                   ?? throw AppProblemException.NotFound("recurring_not_found", "Düzenli kalem bulunamadı.");
        if (r.Action is not null && item.Status == RecurringStatus.Manual)
            throw AppProblemException.BadRequest("manual_item", "Elle eklenen kalem onaylanmaz ya da reddedilmez; silinebilir.");
        if (r.Action == "restore" && item.Status != RecurringStatus.Rejected)
            throw AppProblemException.Conflict("not_rejected", "Yalnız reddedilen kalem geri alınır.");
        if (r.Action == "restore") item.Status = RecurringStatus.Suggested;
        if (r.Action == "confirm") item.Status = RecurringStatus.Confirmed;
        if (r.Action == "reject")
        {
            item.Status = RecurringStatus.Rejected;
            await db.Transactions.Where(t => t.RecurringItemId == item.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RecurringItemId, (Guid?)null), ct);
            await db.CardTransactions.Where(t => t.RecurringItemId == item.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RecurringItemId, (Guid?)null), ct);
        }
        if (r.ExpectedAmount is { } amount)
        {
            (item.ExpectedAmount, item.ForecastAmount, item.AmountVariable, item.PriceIncrease, item.AmountUserSet) =
                (amount, amount, false, false, true);
        }
        if (r.Name is { } name) (item.Name, item.NameUserSet) = (name.Trim(), true);
        if (r.Type is { } type)
        {
            (item.Type, item.TypeUserSet) = (type, true);
            if (!item.AmountUserSet) item.AmountTolerance = options.Value.ToleranceOf(type);
        }
        await db.SaveChangesAsync(ct);
        if (r.Action == "restore") await enrichment.RequestAsync(r.UserId, CancellationToken.None);
        var bothLegs = await OwnTransferLegs.BothLegsVisibleAsync(db, r.UserId, [item], ct);
        return RecurringItemDto.Of(item, bothLegs.Contains(item.Id));
    }
}

/// <param name="Direction">B (gider) / A (gelir); yoksa tipten (maaş ve kişiden gelen transfer gelir, diğerleri gider).</param>
public sealed record CreateRecurringCommand(Guid UserId, string Name, string Type, decimal Amount, int PeriodDays,
    DateOnly NextExpectedDate, string? Direction = null) : IRequest<RecurringItemDto>;

public sealed class CreateRecurringValidator : AbstractValidator<CreateRecurringCommand>
{
    public CreateRecurringValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Type).Must(t => RecurringTypes.All.Contains(t)).WithMessage("Bilinmeyen düzenli kalem tipi.");
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.PeriodDays).Must(p => p is 7 or 14 or 30 or 90 or 365).WithMessage("Periyot 7, 14, 30, 90 ya da 365 gün olmalı.");
        RuleFor(x => x.Direction).Must(d => d is null or "A" or "B").WithMessage("direction A ya da B olmalı.");
    }
}

/// <summary>Elle eklenen kalem (<c>manual</c>): tahmine girer, otomatik inactive olmaz, tespit tutarına/periyoduna dokunmaz.</summary>
public sealed class CreateRecurringHandler(IAppDbContext db, IOptions<RecurringOptions> options)
    : IRequestHandler<CreateRecurringCommand, RecurringItemDto>
{
    public async Task<RecurringItemDto> Handle(CreateRecurringCommand r, CancellationToken ct)
    {
        var item = new RecurringItem
        {
            Id = Guid.NewGuid(), UserId = r.UserId, Type = r.Type, Name = r.Name.Trim(), Status = RecurringStatus.Manual,
            Source = "manual", Direction = r.Direction ?? (r.Type is RecurringTypes.Salary or RecurringTypes.TransferIn ? "A" : "B"),
            ExpectedAmount = r.Amount, ForecastAmount = r.Amount, AmountTolerance = options.Value.ToleranceOf(r.Type),
            PeriodDays = r.PeriodDays, DayOfMonth = RecurringSchedule.IsCalendar(r.PeriodDays) ? r.NextExpectedDate.Day : null,
            NextExpectedDate = r.NextExpectedDate, Activity = RecurringActivity.Active,
            AmountUserSet = true, NameUserSet = true, TypeUserSet = true,
        };
        db.RecurringItems.Add(item);
        await db.SaveChangesAsync(ct);
        return RecurringItemDto.Of(item);
    }
}

public sealed record DeleteRecurringCommand(Guid UserId, Guid Id) : IRequest;

/// <summary>Yalnız elle eklenen kalem silinir; tespit edilenler için ret kullanılır.</summary>
public sealed class DeleteRecurringHandler(IAppDbContext db) : IRequestHandler<DeleteRecurringCommand>
{
    public async Task Handle(DeleteRecurringCommand r, CancellationToken ct)
    {
        var item = await db.RecurringItems.FirstOrDefaultAsync(x => x.Id == r.Id && x.UserId == r.UserId, ct)
                   ?? throw AppProblemException.NotFound("recurring_not_found", "Düzenli kalem bulunamadı.");
        if (item.Status != RecurringStatus.Manual)
            throw AppProblemException.Conflict("not_manual", "Yalnız elle eklenen kalem silinir; tespit edilen kalemi reddedin.");
        db.RecurringItems.Remove(item);
        await db.SaveChangesAsync(ct);
    }
}
