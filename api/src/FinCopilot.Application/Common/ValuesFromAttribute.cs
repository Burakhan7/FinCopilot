using System.Reflection;

namespace FinCopilot.Application.Common;

/// <summary>
/// Yalnız API belgesi için: string alanın alabileceği değerler <paramref name="constants"/> sınıfının <c>public const string</c>
/// alanlarıdır (ör. <c>AlertSeverity</c>). Çalışma davranışını değiştirmez; Api'deki OpenAPI dönüştürücüsü bunu <c>enum</c> yazar.
/// Positional record'da <c>[property: ValuesFrom(typeof(X))]</c> biçiminde kullanılır.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = false)]
public sealed class ValuesFromAttribute(Type constants) : Attribute
{
    public Type Constants { get; } = constants;

    /// <summary>Sabitlerin değerleri, tanım sırasıyla.</summary>
    public IReadOnlyList<string> Values() =>
        Constants.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f is { IsLiteral: true, IsInitOnly: false } && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();
}
