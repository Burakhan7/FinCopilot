import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Bu süreçte kilit (PIN / biyometri / giriş) geçildi mi.
/// Deep link uygulamayı soğuk başlatırsa kilit ekranı atlanmasın diye bakılır.
final appUnlockedProvider = NotifierProvider<AppUnlocked, bool>(
  AppUnlocked.new,
);

class AppUnlocked extends Notifier<bool> {
  @override
  bool build() => false;

  void unlock() => state = true;
}
