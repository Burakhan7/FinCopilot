import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/problem_code_messages.dart';

/// Ekranda gösterilecek mesaj: [ApiException] ise kendi mesajı, değilse genel.
String userMessageOf(Object error) => error is ApiException
    ? error.message
    : 'Beklenmeyen bir hata oluştu. Tekrar dene.';

class ApiException implements Exception {
  const ApiException({
    required this.message,
    this.statusCode,
    this.code,
    this.data,
  });

  factory ApiException.fromDioException(DioException e) {
    switch (e.type) {
      case DioExceptionType.connectionTimeout:
      case DioExceptionType.sendTimeout:
      case DioExceptionType.receiveTimeout:
        return const ApiException(message: 'Bağlantı zaman aşımına uğradı.');
      case DioExceptionType.connectionError:
        return const ApiException(message: 'İnternet bağlantısı bulunamadı.');
      case DioExceptionType.badResponse:
        final statusCode = e.response?.statusCode;
        final data = e.response?.data;
        String message;
        // Backend hataları ProblemDetails: {status, title, code, ...}
        final code = data is Map<String, dynamic> ? data['code'] as String? : null;
        final title = data is Map<String, dynamic> ? data['title'] as String? : null;

        // FluentValidation: {title: "Doğrulama hatası", errors: {Pin: ["..."]}}
        final errors = data is Map<String, dynamic> ? data['errors'] : null;
        final firstValidationError = errors is Map
            ? errors.values
                .whereType<List<dynamic>>()
                .expand((l) => l)
                .whereType<String>()
                .firstOrNull
            : null;

        if (code != null) {
          message = problemCodeMessages[code] ?? title ?? 'Beklenmeyen bir hata oluştu.';
        } else if (firstValidationError != null) {
          message = firstValidationError;
        } else {
          message = switch (statusCode) {
            400 => 'Geçersiz istek.',
            401 => 'Oturum süresi doldu. Lütfen tekrar giriş yapın.',
            403 => 'Bu işlem için yetkiniz yok.',
            404 => 'Kaynak bulunamadı.',
            409 => 'Çakışma: bu işlem zaten yapılmış.',
            422 => 'Gönderilen veri doğrulanamadı.',
            429 => 'Çok fazla istek. Lütfen biraz bekleyin.',
            500 => 'Sunucu hatası. Lütfen daha sonra tekrar deneyin.',
            _ => 'Beklenmeyen bir hata oluştu ($statusCode).',
          };
        }

        return ApiException(
          message: message,
          statusCode: statusCode,
          code: code,
          data: data,
        );
      default:
        return ApiException(message: e.message ?? 'Bilinmeyen hata.');
    }
  }

  final String message;
  final int? statusCode;

  /// ProblemDetails `code` alanı (ör. `otp_invalid`) — istemci buna göre dallanır.
  final String? code;
  final dynamic data;

  @override
  String toString() => 'ApiException($statusCode, $code): $message';
}
