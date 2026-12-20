using System.Text;
using FinCopilot.RuleEval;

// Kullanım: dotnet run --project api/tools/FinCopilot.RuleEval -- <girdi.csv> <çıktı.csv>
//           dotnet run --project api/tools/FinCopilot.RuleEval -- --calibrate-threshold <girdi.csv> <çıktı.csv> [rapor.md]
//           (rapor.md verilirse yanına aynı adla .svg grafik)
var calibrate = args.Length is 3 or 4 && args[0] == "--calibrate-threshold";
if (args.Length != 2 && !calibrate)
{
    Console.Error.WriteLine("Kullanım: FinCopilot.RuleEval <girdi.csv> <çıktı.csv>\n" +
                            "          FinCopilot.RuleEval --calibrate-threshold <girdi.csv> <çıktı.csv> [rapor.md]");
    return 2;
}

try
{
    if (calibrate)
    {
        ThresholdCalibrator.Result result;
        using (var reader = new StreamReader(args[1], Encoding.UTF8)) result = ThresholdCalibrator.Run(reader);
        using (var writer = new StreamWriter(args[2], false, new UTF8Encoding(false))) ThresholdCalibrator.WriteCsv(writer, result);
        var report = ThresholdCalibrator.Markdown(result);
        if (args.Length == 4)
        {
            File.WriteAllText(args[3], report + "\n", new UTF8Encoding(false));
            File.WriteAllText(Path.ChangeExtension(args[3], ".svg"), ThresholdCalibrator.Svg(result), new UTF8Encoding(false));
        }
        Console.WriteLine(report);
        return 0;
    }
    using var input = new StreamReader(args[0], Encoding.UTF8);
    using var output = new StreamWriter(args[1], false, new UTF8Encoding(false));
    var decided = RuleEvaluator.Run(input, output, out var mcc);
    Console.WriteLine($"Kurallar {decided} işleme karar verdi: {args[1]}");
    if (mcc is not null)
    {
        Console.WriteLine(mcc.Report());
        Console.WriteLine(mcc.TypeReport());
    }
    return 0;
}
catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
