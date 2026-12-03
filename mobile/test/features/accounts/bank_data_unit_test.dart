import 'package:fincopilot/core/format/formatters.dart';
import 'package:fincopilot/features/accounts/domain/bank_data_models.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Fmt.money', () {
    test('Türkçe ayraçlar ve sembol', () {
      expect(Fmt.money(1234.5, 'TRY'), '1.234,50 ₺');
      expect(Fmt.money(-250, 'TRY'), '-250,00 ₺');
      expect(Fmt.money(0.1, 'USD'), '0,10 \$');
      expect(Fmt.money(1000000, 'EUR'), '1.000.000,00 €');
      expect(Fmt.money(5, 'CHF'), '5,00 CHF');
    });
  });

  test('Fmt.daysUntil gün sınırına göre sayar', () {
    final today = DateTime(2026, 12, 3, 23, 59);
    expect(Fmt.daysUntil(DateTime(2026, 12, 3), today: today), 0);
    expect(Fmt.daysUntil(DateTime(2026, 12, 4), today: today), 1);
    expect(Fmt.daysUntil(DateTime(2026, 12, 1), today: today), -2);
    expect(Fmt.daysUntil(DateTime(2027, 1, 2), today: today), 30);
  });

  group('modeller', () {
    test('tam sayı tutarlar double olur, null bakiye desteklenir', () {
      final a = Account.fromJson({
        'id': 'a',
        'hhsKod': '9001',
        'bankName': 'X',
        'hspNoMasked': null,
        'name': null,
        'paraBirimi': 'TRY',
        'hspTip': null,
        'balance': {
          'bkyTtr': 100,
          'kulKrdTtr': null,
          'paraBirimi': 'TRY',
          'bkyZmn': '2026-12-03T09:30:00+03:00',
        },
      });
      expect(a.balance!.amount, 100.0);
      expect(a.balance!.availableOverdraft, isNull);

      final b = Account.fromJson({
        'id': 'b',
        'hhsKod': '9001',
        'bankName': 'X',
        'paraBirimi': 'TRY',
        'balance': null,
      });
      expect(b.balance, isNull);
    });

    test('kart tipi ve ekstre (DateOnly)', () {
      final c = PaymentCard.fromJson({
        'id': 'k',
        'hhsKod': '9001',
        'bankName': 'X',
        'sonNo': '4321',
        'kartTipi': 'K',
        'name': null,
        'lastStatement': {
          'statementDate': '2026-11-25',
          'dueDate': '2026-12-05',
          'periodDebt': 10,
          'minPayment': 3,
          'creditLimit': null,
          'usedLimit': null,
        },
      });
      expect(c.type, CardType.credit);
      expect(c.lastStatement!.dueDate, DateTime(2026, 12, 5));
      expect(c.lastStatement!.creditLimit, isNull);
      expect(CardType.of('X'), CardType.other);
    });
  });
}
