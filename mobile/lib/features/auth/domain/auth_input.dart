/// Backend'deki `PhoneNumber.TryNormalize` ve `AuthValidationRules` ile aynı
/// kurallar — hatayı sunucuya gitmeden göstermek için.
abstract final class AuthInput {
  /// Türkiye cep numarasını E.164'e (`+905XXXXXXXXX`) çevirir; geçersizse null.
  static String? normalizePhone(String input) {
    var d = input.replaceAll(RegExp(r'[\s\-()]'), '');
    if (d.startsWith('+90')) {
      d = d.substring(3);
    } else if (d.startsWith('0090')) {
      d = d.substring(4);
    } else if (d.startsWith('90') && d.length == 12) {
      d = d.substring(2);
    } else if (d.startsWith('0') && d.length == 11) {
      d = d.substring(1);
    }
    return RegExp(r'^5\d{9}$').hasMatch(d) ? '+90$d' : null;
  }

  /// `+905321234567` → `+90 532 123 45 67`
  static String formatPhone(String e164) {
    if (!RegExp(r'^\+905\d{9}$').hasMatch(e164)) return e164;
    final d = e164.substring(3);
    return '+90 ${d.substring(0, 3)} ${d.substring(3, 6)} '
        '${d.substring(6, 8)} ${d.substring(8)}';
  }

  /// PIN kuralı hatası veya null. Backend: 6 rakam, aynı/ardışık rakamlar yasak.
  static String? pinError(String pin) {
    if (!RegExp(r'^\d{6}$').hasMatch(pin)) return 'PIN 6 haneli rakam olmalı.';
    var same = true, asc = true, desc = true;
    for (var i = 1; i < pin.length; i++) {
      final diff = pin.codeUnitAt(i) - pin.codeUnitAt(i - 1);
      same &= diff == 0;
      asc &= diff == 1;
      desc &= diff == -1;
    }
    if (same || asc || desc) {
      return 'Bu PIN çok kolay tahmin edilir (aynı ya da ardışık rakamlar).';
    }
    return null;
  }

  /// Backend: 2–200 karakter.
  static String? fullNameError(String name) {
    final n = name.trim();
    if (n.length < 2) return 'Adını ve soyadını gir.';
    if (n.length > 200) return 'İsim çok uzun.';
    return null;
  }
}
