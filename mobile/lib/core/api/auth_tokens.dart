/// `register`, `login` ve `refresh` uçlarının döndürdüğü token çifti.
/// Backend: `AuthTokens(accessToken, accessTokenExpiresAt, refreshToken, refreshTokenExpiresAt)`.
class AuthTokens {
  const AuthTokens({required this.accessToken, required this.refreshToken});

  factory AuthTokens.fromJson(Map<String, dynamic> json) => AuthTokens(
        accessToken: json['accessToken'] as String,
        refreshToken: json['refreshToken'] as String,
      );

  final String accessToken;
  final String refreshToken;
}
