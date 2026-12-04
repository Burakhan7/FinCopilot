/// T.C. kimlik numarası algoritması (backend `Tckn.IsValid` ile aynı): 11 hane, ilk hane 0 değil,
/// 10. ve 11. haneler kontrol hanesi.
bool isValidTckn(String tckn) {
  if (tckn.length != 11 || !RegExp(r'^[1-9]\d{10}$').hasMatch(tckn)) {
    return false;
  }
  final d = tckn.codeUnits.map((c) => c - 48).toList();
  final odd = d[0] + d[2] + d[4] + d[6] + d[8];
  final even = d[1] + d[3] + d[5] + d[7];
  final d10 = ((odd * 7 - even) % 10 + 10) % 10;
  final d11 = d.take(10).reduce((a, b) => a + b) % 10;
  return d[9] == d10 && d[10] == d11;
}
