import 'package:dio/dio.dart';
import 'package:fincopilot/core/api/api_exception.dart';

/// Repository çağrılarını sarar: [DioException] → [ApiException].
Future<T> apiCall<T>(Future<T> Function() body) async {
  try {
    return await body();
  } on DioException catch (e) {
    throw ApiException.fromDioException(e);
  }
}
