using System.Text;
using FinCopilot.RuleEval;

// Kullanım: dotnet run --project api/tools/FinCopilot.RuleEval -- <girdi.csv> <çıktı.csv>
if (args.Length != 2)
{
    Console.Error.WriteLine("Kullanım: FinCopilot.RuleEval <girdi.csv> <çıktı.csv>");
    return 2;
}

try
{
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
