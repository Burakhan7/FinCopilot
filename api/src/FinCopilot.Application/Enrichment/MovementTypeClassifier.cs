using System.Text.RegularExpressions;

namespace FinCopilot.Application.Enrichment;

/// <summary>Hareket tipi (İP4-3d-8). Her tipin kendi aşama zinciri var (<see cref="CategoryRules"/>).</summary>
public enum MovementType
{
    CardPurchase, CardRefund, CardPayment, Installment, BankFee, CcPayment, TransferOwn,
    TransferPerson, TransferOrg, Bill, Salary, Atm, DebitPurchase, Other,
}

/// <summary>
/// Hareketin tipini bulur (saf fonksiyon). Kart tarafı <c>islemTuru</c>'na dayanmaz (ÖHVPS 09'da yok): yön
/// (<c>borcAlacak</c>), MCC, taksit alanları ve açıklama (maskeli faiz/komisyon dahil). Hesap tarafı: <c>islTur</c>,
/// <c>islAmc</c>, yön, kendi hesabı ve karşı tarafın kurum olup olmadığı.
/// </summary>
public static class MovementTypeClassifier
{
    /// <summary>Kartta alacak (A) satırında ödeme ifadesi: "ODEMENIZ ICIN TESEKKUR EDERIZ", "HESAPTAN ODEME".</summary>
    private static readonly HashSet<string> PaymentWords = ["ODEME", "ODEMESI", "ODEMENIZ", "TESEKKUR"];

    /// <summary>Kartta MCC'siz borç satırında banka masrafı sözcükleri.</summary>
    private static readonly HashSet<string> FeeWords =
        ["FAIZ", "FAIZI", "KOMISYON", "KOMISYONU", "BSMV", "KKDF", "UCRET", "UCRETI", "MASRAF", "MASRAFI"];

    /// <summary>Hesapta masraf satırı sözcükleri (karşı tarafsız borç satırında). "ÜCRET" tek başına sayılmaz (ör. kişiye
    /// "okul ücreti"); ancak tahsilat sözcüğüyle birlikte (<see cref="CollectionWords"/>).</summary>
    private static readonly HashSet<string> AccountFeeWords =
        ["FAIZ", "FAIZI", "KOMISYON", "KOMISYONU", "BSMV", "KKDF", "MASRAF", "MASRAFI"];

    private static readonly HashSet<string> ChargeWords = ["UCRET", "UCRETI"];
    private static readonly HashSet<string> CollectionWords = ["TAHSILAT", "TAHSILATI"];

    /// <summary>ÖHVPS'nin maskelediği hassas kelimeler; maskeli biçim "***Z" (ilk 3 harf) ya da "****" (tamamı).</summary>
    private static readonly string[] MaskedWords = ["FAIZ", "FAIZI", "KOMISYON", "KOMISYONU"];

    private static readonly Regex Tokens = new("[^A-Z0-9*]+", RegexOptions.Compiled);
    private static readonly Regex Masked = new(@"^(\*{3,})([A-Z]*)$", RegexOptions.Compiled);

    public static readonly IReadOnlySet<string> CashMccs = new HashSet<string> { "6010", "6011" };

    public static MovementType Classify(CategorizationInput tx, CategorizationContext ctx) =>
        tx.Kind == "card" ? Card(tx) : Account(tx, ctx);

    private static MovementType Card(CategorizationInput tx)
    {
        if (tx.Direction == "A") return HasWord(tx.Description, PaymentWords) ? MovementType.CardPayment : MovementType.CardRefund;
        if (tx.Mcc is null && (HasWord(tx.Description, FeeWords) || HasMaskedWord(tx.RawDescription))) return MovementType.BankFee;
        if (tx.Mcc is { } mcc && CashMccs.Contains(mcc)) return MovementType.Atm; // doğrulanmalı (README)
        if (tx.InstallmentCount > 1) return MovementType.Installment;
        return MovementType.CardPurchase;
    }

    private static MovementType Account(CategorizationInput tx, CategorizationContext ctx)
    {
        if (CategoryRules.IsOwnTransfer(tx, ctx)) return MovementType.TransferOwn;
        switch (tx.IslTur)
        {
            case "KK_ODEMESI": return MovementType.CcPayment;
            case "UCRET_KOMISYON_FAIZ": return MovementType.BankFee;
            case "KURUM_FATURA_ODEMESI": return MovementType.Bill;
            case "PARA_CEKME" or "PARA_YATIRMA": return MovementType.Atm;
            case "UYE_ISYERI_ISLEMLERI": return MovementType.DebitPurchase;
        }
        if (IsAccountFee(tx)) return MovementType.BankFee;
        if (tx is { IslAmc: "05", Direction: "A" }) return MovementType.Salary;
        if (tx.IslTur is { } t && CategoryRules.TransferTypes.Contains(t))
            return OrganizationRules.KindOf(tx.Counterparty, tx.Description) == OrganizationKind.None
                ? MovementType.TransferPerson : MovementType.TransferOrg;
        return MovementType.Other;
    }

    /// <summary>
    /// Banka, transferin masrafını ayrı satırla ve transferin türüyle (ör. islTur HAVALE) tahsil edebilir:
    /// "… REFERANSLI HAVALE KOMİSYONU TAHSİLATI", "… HAVALE - BSMV TAHSİLATI". Karşı taraf yoktur; kişi transferi sanılmasın.
    /// Koşul: borç, karşı taraf boş, açıklamada masraf sözcüğü ya da ücret + tahsilat. Maskeli sözcük yalnız kısmi maskeyle
    /// ("***Z"): tam maske "****" hesapta kart numarası maskesiyle karışır (KK ödemesi "KART **** TAHSILAT"). islTur'un
    /// ÖHVPS'te bu satırlarda ne geldiği doğrulanmalı (README).
    /// </summary>
    private static bool IsAccountFee(CategorizationInput tx) =>
        tx.Direction == "B" && string.IsNullOrEmpty(tx.Counterparty)
        && (HasWord(tx.Description, AccountFeeWords) || HasMaskedWord(tx.RawDescription, allowFullMask: false)
            || (HasWord(tx.Description, ChargeWords) && HasWord(tx.Description, CollectionWords)));

    /// <summary>Raporlama ve gerekçe için tip adı (snake_case, plan tablosundaki gibi).</summary>
    public static string Name(MovementType t) => t switch
    {
        MovementType.CardPurchase => "card_purchase",
        MovementType.CardRefund => "card_refund",
        MovementType.CardPayment => "card_payment",
        MovementType.Installment => "installment",
        MovementType.BankFee => "bank_fee",
        MovementType.CcPayment => "cc_payment",
        MovementType.TransferOwn => "transfer_own",
        MovementType.TransferPerson => "transfer_person",
        MovementType.TransferOrg => "transfer_org",
        MovementType.Bill => "bill",
        MovementType.Salary => "salary",
        MovementType.Atm => "atm",
        MovementType.DebitPurchase => "debit_purchase",
        _ => "other",
    };

    /// <summary>Kartın alacak satırındaki ödeme ifadesi (normalize açıklama); yoksa A satırı iade sayılır.</summary>
    public static bool HasPaymentWord(string normalized) => HasWord(normalized, PaymentWords);

    private static bool HasWord(string normalized, HashSet<string> words) =>
        Tokens.Split(normalized).Any(words.Contains);

    /// <summary>Ham açıklamada maskeli hassas kelime: yıldız sayısı + kalan harfler kelimenin uzunluğuna eşit.</summary>
    public static bool HasMaskedWord(string? raw) => HasMaskedWord(raw, allowFullMask: true);

    private static bool HasMaskedWord(string? raw, bool allowFullMask)
    {
        if (string.IsNullOrEmpty(raw)) return false;
        foreach (var token in Tokens.Split(raw.ToUpperInvariant().Replace('İ', 'I')))
        {
            if (Masked.Match(token) is not { Success: true } m) continue;
            var (stars, rest) = (m.Groups[1].Value.Length, m.Groups[2].Value);
            if (rest.Length == 0 && !allowFullMask) continue;
            if (MaskedWords.Any(w => stars + rest.Length == w.Length && w.EndsWith(rest, StringComparison.Ordinal)))
                return true;
        }
        return false;
    }
}
