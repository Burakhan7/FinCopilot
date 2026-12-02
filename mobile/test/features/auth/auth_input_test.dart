import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/features/auth/domain/auth_input.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('normalizePhone (backend PhoneNumber.TryNormalize ile aynı)', () {
    for (final input in [
      '5321234567',
      '05321234567',
      '+905321234567',
      '905321234567',
      '00905321234567',
      '0 (532) 123-45-67',
    ]) {
      test('"$input" → +905321234567', () {
        expect(AuthInput.normalizePhone(input), '+905321234567');
      });
    }

    for (final input in ['', '4321234567', '532123456', '53212345678', '+4915112345678']) {
      test('"$input" geçersiz', () {
        expect(AuthInput.normalizePhone(input), isNull);
      });
    }
  });

  test('formatPhone', () {
    expect(AuthInput.formatPhone('+905321234567'), '+90 532 123 45 67');
  });

  group('pinError (backend ValidPin ile aynı)', () {
    test('geçerli', () {
      expect(AuthInput.pinError('482915'), isNull);
      expect(AuthInput.pinError('112233'), isNull);
    });
    test('zayıf veya biçimsiz', () {
      for (final pin in ['111111', '123456', '654321', '12345', '12a456']) {
        expect(AuthInput.pinError(pin), isNotNull, reason: pin);
      }
    });
  });

  group('ApiException ProblemDetails', () {
    DioException problem(int status, Map<String, dynamic> body) => DioException(
          requestOptions: RequestOptions(path: '/x'),
          type: DioExceptionType.badResponse,
          response: Response(
            requestOptions: RequestOptions(path: '/x'),
            statusCode: status,
            data: body,
          ),
        );

    test('bilinen code → Türkçe mesaj', () {
      final e = ApiException.fromDioException(
          problem(429, {'title': 'x', 'code': 'otp_cooldown'}));
      expect(e.code, 'otp_cooldown');
      expect(e.message, 'Yeni kod istemeden önce biraz bekle.');
    });

    test('bilinmeyen code → backend title', () {
      final e = ApiException.fromDioException(problem(423, {
        'title': 'Çok fazla hatalı PIN. 15 dakika sonra tekrar deneyin.',
        'code': 'account_locked',
      }));
      expect(e.message, contains('15 dakika'));
    });

    test('doğrulama hatası → ilk alan mesajı', () {
      final e = ApiException.fromDioException(problem(400, {
        'title': 'Doğrulama hatası',
        'errors': {
          'Pin': ['PIN çok kolay tahmin edilebilir (aynı ya da ardışık rakamlar).'],
        },
      }));
      expect(e.code, isNull);
      expect(e.message, startsWith('PIN çok kolay'));
    });
  });
}
