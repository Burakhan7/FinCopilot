import 'package:app_links/app_links.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:fincopilot/core/constants/app_constants.dart';

/// Uygulamaya gelen bağlantılar (ilk açılıştaki dahil). Testte override edilir.
final deepLinkSourceProvider = Provider<Stream<Uri>>((ref) {
  // Eklenti yoksa (test, web) hata akışı yerine sessiz kal.
  return AppLinks().uriLinkStream.handleError((Object _) {});
});

final incomingLinkProvider = StreamProvider<Uri>(
  (ref) => ref.watch(deepLinkSourceProvider),
  retry: (_, _) => null,
);

/// Banka GKD sayfası gibi adresleri cihazın tarayıcısında açar.
final externalUrlOpenerProvider = Provider<Future<bool> Function(Uri)>((ref) {
  return (uri) async {
    try {
      return await launchUrl(uri, mode: LaunchMode.externalApplication);
    } catch (_) {
      return false;
    }
  };
});

/// Bankanın GKD sonrası dönüşü: `fincopilot://gkd-donus?rizaNo=…&drmKod=…[&yetKod=…]`
/// (backend `Hhs:RedirectUri`). Uygulama içinde `/gkd-donus?…` rotasına çevrilir.
abstract final class GkdLinks {
  static const routePath = '/gkd-donus';

  static bool matches(Uri uri) =>
      uri.scheme == AppConstants.deepLinkScheme &&
      uri.host == AppConstants.deepLinkHost;

  static String toLocation(Uri uri) => Uri(
    path: routePath,
    queryParameters: uri.queryParameters.isEmpty ? null : uri.queryParameters,
  ).toString();
}
