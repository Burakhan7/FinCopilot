using FinCopilot.RuleEval;

namespace FinCopilot.UnitTests.RuleEval;

/// <summary>İP4-3d-9b baraj kalibrasyonu: sızıntısız sözlük ve tarama.</summary>
public class ThresholdCalibratorTests
{
    private const string Header = "user,date,hhsKod,description,label,window,mcc";

    private static string Pos(string merchant) => $"\"POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : {merchant} MUTABAKAT : 1\"";

    [Fact]
    public void Leave_one_out_does_not_learn_from_the_row_itself()
    {
        // Tek gözlemli işyeri kendi MCC'sinden öğrenemez; iki gözlemli öğrenir. Eski ay ikisinden de öğrenir.
        var csv = string.Join('\n', Header,
            $"u,2026-11-10,9003,{Pos("ZQX KASAP 1 KADIKOY")},market,1,5411",
            $"u,2026-11-12,9003,{Pos("ZQX KASAP 2 USKUDAR")},market,1,5411",
            $"u,2026-11-14,9003,{Pos("ZQY BUTIK 3 KONAK")},giyim,1,5621",
            $"u,2026-03-01,9003,{Pos("ZQY BUTIK 9 BORNOVA")},giyim,0,",
            $"u,2026-03-02,9003,{Pos("ZQX KASAP 5 MALTEPE")},market,0,");

        var r = ThresholdCalibrator.Run(new StringReader(csv));

        var loo = r.LeaveOneOut.Single(p => p.Threshold == 0.60m);
        Assert.Equal((3, 2, 2), (loo.N, loo.Covered, loo.Correct));
        var time = r.TimeSplit.Single(p => p.Threshold == 0.60m);
        Assert.Equal((2, 2, 2), (time.N, time.Covered, time.Correct));
        Assert.Equal(0, r.TimeSplit.Single(p => p.Threshold == 0.95m).Covered); // tam yayılım 0,90
        Assert.Equal((0.50m, 0.55m), (r.Selected, r.Recommended));
        Assert.Equal((2, 0), (r.DictionaryKeys, r.Conflicts));
    }

    [Fact]
    public void Conflicting_keys_do_not_spread_and_model_columns_are_used()
    {
        var csv = string.Join('\n', Header + ",model_category,model_probability",
            $"u,2026-11-10,9003,{Pos("ZQX DUKKAN 1")},market,1,5411,market,0.9",
            $"u,2026-11-11,9003,{Pos("ZQX DUKKAN 2")},market,1,5814,market,0.9",
            $"u,2026-02-01,9003,{Pos("ZQX DUKKAN 3")},market,0,,yeme-icme,0.70");

        var r = ThresholdCalibrator.Run(new StringReader(csv));

        Assert.Equal(1, r.Conflicts);
        var old = r.TimeSplit.Single(p => p.Threshold == 0.50m); // yalnız model: 0,70 × 0,8 = 0,56 (yanlış)
        Assert.Equal((1, 1, 0), (old.N, old.Covered, old.Correct));
        Assert.Equal(0, r.TimeSplit.Single(p => p.Threshold == 0.60m).Covered);
        Assert.Contains("model sütunları var", ThresholdCalibrator.Markdown(r));
    }
}
