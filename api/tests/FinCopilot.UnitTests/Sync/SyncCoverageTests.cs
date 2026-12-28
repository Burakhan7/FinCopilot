using FinCopilot.Application.Sync;
using FinCopilot.Domain.Consents;
using W = FinCopilot.Application.Sync.SyncService.SyncWindow;

namespace FinCopilot.UnitTests.Sync;

/// <summary>Verinin kesintisiz olarak hangi ana kadar senkronlandığı (Worker kapalıyken oluşan boşluklar).</summary>
public class SyncCoverageTests
{
    private static readonly Guid C = Guid.NewGuid();
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(3));

    private static W Win(string kind, int startDay, int endDay) => new(C, kind, T0.AddDays(startDay), T0.AddDays(endDay));

    private static DateTimeOffset Day(int d) => T0.AddDays(d);

    [Fact]
    public void Nothing_synced_means_no_coverage() =>
        Assert.Null(SyncService.ContiguousEnd([]));

    [Fact]
    public void Backfill_then_overlapping_scheduled_runs_extend_coverage() =>
        Assert.Equal(Day(102), SyncService.ContiguousEnd([
            Win(SyncKind.Backfill, 0, 100),
            Win(SyncKind.Scheduled, 99, 100),
            Win(SyncKind.Scheduled, 100, 101),
            Win(SyncKind.Scheduled, 101, 102),
        ]));

    [Fact]
    public void Scheduled_run_after_a_gap_does_not_hide_the_gap()
    {
        // Worker 30 gün kapalı kaldı; sonra çalışan zamanlı senkron sadece son 24 saati çekti.
        var end = SyncService.ContiguousEnd([
            Win(SyncKind.Backfill, 0, 100),
            Win(SyncKind.Scheduled, 129, 130),
        ]);

        Assert.Equal(Day(100), end);
    }

    [Fact]
    public void User_refresh_from_coverage_end_closes_the_gap_and_reconnects_later_runs() =>
        Assert.Equal(Day(131), SyncService.ContiguousEnd([
            Win(SyncKind.Backfill, 0, 100),
            Win(SyncKind.Scheduled, 129, 130),
            Win(SyncKind.Scheduled, 130, 131),
            Win(SyncKind.UserRefresh, 100, 130), // boşluk kapandı (1 saat örtüşme dahil)
        ]));

    [Fact]
    public void Scheduled_runs_alone_never_start_coverage()
    {
        // İlk yükleme başarısız olduysa son 24 saatlik senkronlar geçmişi kapsamaz.
        Assert.Null(SyncService.ContiguousEnd([Win(SyncKind.Scheduled, 99, 100), Win(SyncKind.Scheduled, 100, 101)]));
    }

    [Fact]
    public void Coverage_starts_at_the_window_that_starts_the_chain()
    {
        Assert.Null(SyncService.ContiguousStart([]));
        Assert.Null(SyncService.ContiguousStart([Win(SyncKind.Scheduled, 99, 100)]));
        // Önceki zamanlı senkron zinciri başlatmaz; başlangıç ilk yüklemenin penceresi.
        Assert.Equal(Day(5), SyncService.ContiguousStart([Win(SyncKind.Scheduled, 1, 2), Win(SyncKind.Backfill, 5, 100), Win(SyncKind.Scheduled, 99, 101)]));
    }

    [Fact]
    public void Renewed_consent_that_continues_the_old_one_does_not_move_the_start()
    {
        // Eski rıza 0. günden (ilk yükleme) 180. güne kadar kesintisiz; izin 180. günde yenilendi, yeni rızanın ilk yüklemesi
        // geçmişte daha geç bir yerden (−365 gün kuralı: 180 − 365 + 365 = 50. gün gibi) başlar ve eskisinin içine düşer.
        var renewed = Guid.NewGuid();
        var start = SyncService.ContiguousStart([
            Win(SyncKind.Backfill, 0, 100),
            Win(SyncKind.UserRefresh, 99, 180),
            new W(renewed, SyncKind.Backfill, Day(50), Day(180)),
            new W(renewed, SyncKind.Scheduled, Day(179), Day(200)),
        ]);
        Assert.Equal(Day(0), start);
    }

    [Fact]
    public void Coverage_ignores_order_of_records() =>
        Assert.Equal(Day(102), SyncService.ContiguousEnd([
            Win(SyncKind.Scheduled, 101, 102),
            Win(SyncKind.Backfill, 0, 100),
            Win(SyncKind.Scheduled, 100, 101),
        ]));
}
