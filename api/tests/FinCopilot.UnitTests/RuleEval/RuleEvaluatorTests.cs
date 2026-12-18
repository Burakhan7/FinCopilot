using FinCopilot.RuleEval;

namespace FinCopilot.UnitTests.RuleEval;

/// <summary>ai-service değerlendirmesinin kullandığı kural aracı (api/tools/FinCopilot.RuleEval).</summary>
public class RuleEvaluatorTests
{
    private static List<Dictionary<string, string>> Evaluate(string csv)
    {
        var output = new StringWriter();
        RuleEvaluator.Run(new StringReader(csv), output);
        return Csv.Read(new StringReader(output.ToString()));
    }

    [Fact]
    public void Applies_rule_stages_and_leaves_undecided_rows_empty()
    {
        var rows = Evaluate("""
            id,kind,description,counterparty,islTur,islAmc,direction,owner
            1,card,"MIGROS 4521 KADIKOY TR",,ALISVERIS,,B,
            2,account,"EFT - DORUK YAZILIM - MAAS ODEMESI",DORUK YAZILIM TEKNOLOJI AS,EFT,05,A,
            3,account,"KREDI KARTI ODEMESI PLATINUM ****7731",,KK_ODEMESI,,B,
            4,account,"FAST - MEHMET KAYA - aktarim",MEHMET KAYA,FAST,,A,MEHMET KAYA
            5,card,"BILINMEYEN ISYERI, KADIKOY",,ALISVERIS,,B,
            6,card,"TRENDYOL.COM",,ALISVERIS,,B,
            """);

        Assert.Equal(["1", "2", "3", "4", "5", "6"], rows.Select(r => r["id"]));
        Assert.Equal(("market", "fusion", "0.85"), Row(rows[0]));
        Assert.Equal(("maas", "islAmc", "0.95"), Row(rows[1]));
        Assert.Equal(("kredi-karti-odemesi", "islTur", "0.95"), Row(rows[2]));
        Assert.Equal(("kendi-hesaplari-arasi", "rule", "0.95"), Row(rows[3]));
        Assert.Equal(["card_purchase", "salary", "cc_payment", "transfer_own", "card_purchase", "card_purchase"], rows.Select(r => r["type"]));
        Assert.Equal("liste: MIGROS", rows[0]["reason"]);
        Assert.Equal(("", "", ""), Row(rows[4]));
        Assert.Equal(("", "", ""), Row(rows[5])); // pazar yeri: işyeri bulunur, kategori modele kalır
        Assert.Equal(["MIGROS", "", "", "", "", "TRENDYOL"], rows.Select(r => r["merchant"]));
    }

    [Fact]
    public void Reports_accuracy_per_movement_type()
    {
        var csv = """
            kind,description,counterparty,islTur,islAmc,direction,label
            account,"FAST GIDEN - SELIN AKSOY - kira",SELIN AKSOY,FAST,99,B,kira
            account,"FAST GIDEN - SELIN AKSOY - kira",SELIN AKSOY,FAST,01,B,kira
            account,"FAST - HATICE YILMAZ - harclik",HATICE YILMAZ,FAST,07,A,burs-harclik
            account,"FAST GIDEN - AHMET DEMIR - borc",AHMET DEMIR,FAST,,B,diger
            card,"MIGROS 4521",,,,B,market
            """;
        RuleEvaluator.Run(new StringReader(csv), new StringWriter(), out var report);

        Assert.NotNull(report);
        Assert.Equal(0.75, report.TypeAccuracy("transfer_person"));
        Assert.Equal(1.0, report.TypeAccuracy("card_purchase"));
        Assert.Null(report.TypeAccuracy("salary"));
        Assert.Contains("| transfer_person | 4 | 100.0% | 75.0% | diger → transfer-giden (1) |", report.TypeReport());
    }

    [Fact]
    public void Csv_round_trips_quotes_commas_and_newlines()
    {
        var output = new StringWriter();
        Csv.Write(output, ["a", "b"], [["x,y", "say \"hi\""], ["satir\nsonu", null]]);
        var rows = Csv.Read(new StringReader(output.ToString()));
        Assert.Equal("x,y", rows[0]["a"]);
        Assert.Equal("say \"hi\"", rows[0]["b"]);
        Assert.Equal("satir\nsonu", rows[1]["a"]);
        Assert.Equal("", rows[1]["b"]);
    }

    [Fact]
    public void Rejects_missing_columns()
    {
        Assert.Throws<FormatException>(() => Evaluate("id,kind\n1,card\n"));
    }

    private static (string, string, string) Row(Dictionary<string, string> r) =>
        (r["rule_category"], r["rule_source"], r["confidence"]);
}
