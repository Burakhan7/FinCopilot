import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:flutter/services.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:fincopilot/core/api/api_exception.dart';
import 'package:fincopilot/core/storage/secure_storage.dart';
import 'package:fincopilot/core/theme/app_colors.dart';
import 'package:fincopilot/core/utils/tckn.dart';
import 'package:fincopilot/features/consent/data/consent_repository.dart';

/// Banka seçim ve rıza oluşturma ekranı.
/// Akış: Banka seç → izinleri onayla → POST /consents → HHS GKD sayfasına yönlendir
class BankConnectScreen extends ConsumerStatefulWidget {
  const BankConnectScreen({super.key});

  @override
  ConsumerState<BankConnectScreen> createState() => _BankConnectScreenState();
}

class _BankConnectScreenState extends ConsumerState<BankConnectScreen> {
  String? _selectedBankCode;
  bool _isLoading = false;

  Future<void> _startConsent() async {
    if (_selectedBankCode == null) return;

    setState(() => _isLoading = true);

    try {
      final repo = ref.read(consentRepositoryProvider);

      // ÖHVPS rızası kimlik ister: TCKN ilk banka bağlamada bir kez alınır.
      if (!await repo.hasTckn()) {
        final tckn = await _askTckn();
        if (tckn == null) return;
        await repo.setTckn(tckn);
        ref.invalidate(meProvider);
      }

      // 1. POST /consents → 2. dönüşte callback için rıza kimliğini sakla → 3. banka sayfasına git
      final consent = await repo.create(_selectedBankCode!);
      await ref
          .read(secureStorageProvider)
          .setPendingConsentId(consent.consentId);
      await launchUrl(Uri.parse(consent.gkdUrl), webOnlyWindowName: '_self');
    } on ApiException catch (e) {
      if (mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(SnackBar(content: Text(e.message)));
      }
    } finally {
      if (mounted) setState(() => _isLoading = false);
    }
  }

  Future<String?> _askTckn() {
    final controller = TextEditingController();
    return showDialog<String>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('T.C. Kimlik Numarası'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Banka, bağlantıyı onaylarken kimliğini doğrular. Numaran şifreli saklanır.',
            ),
            const SizedBox(height: 12),
            TextField(
              controller: controller,
              autofocus: true,
              keyboardType: TextInputType.number,
              maxLength: 11,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly],
              decoration: const InputDecoration(labelText: 'TCKN'),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('Vazgeç'),
          ),
          FilledButton(
            onPressed: () => isValidTckn(controller.text)
                ? Navigator.pop(context, controller.text)
                : ScaffoldMessenger.of(context).showSnackBar(
                    const SnackBar(
                      content: Text('Geçerli bir T.C. kimlik numarası gir.'),
                    ),
                  ),
            child: const Text('Devam'),
          ),
        ],
      ),
    ).whenComplete(controller.dispose);
  }

  @override
  Widget build(BuildContext context) {
    final banks = ref.watch(banksProvider);
    final theme = Theme.of(context);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Banka Bağla'),
        leading: IconButton(
          icon: const Icon(Icons.close),
          onPressed: () => context.pop(),
        ),
      ),
      body: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Banka Seç',
              style: theme.textTheme.titleMedium?.copyWith(
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 8),
            Text(
              'Hesap ve kart bilgilerini görüntülemek istediğin bankayı seç.',
              style: theme.textTheme.bodyMedium?.copyWith(
                color: AppColors.textSecondaryLight,
              ),
            ),
            const SizedBox(height: 8),
            // Kayıtlı kimlik numarası (banka bu numarayla doğrular); yanlışsa düzeltilebilir.
            if (ref.watch(meProvider).value?.tcknMasked case final masked?)
              Row(
                children: [
                  Text(
                    'Kimlik no: $masked',
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: AppColors.textSecondaryLight,
                    ),
                  ),
                  TextButton(
                    onPressed: () => context.goNamed('tcknEdit'),
                    child: const Text('Düzenle'),
                  ),
                ],
              ),
            const SizedBox(height: 8),

            // Banka listesi
            Expanded(
              child: banks.when(
                loading: () => const Center(child: CircularProgressIndicator()),
                error: (e, _) =>
                    Center(child: Text(ApiException.from(e).message)),
                data: (banks) => ListView.separated(
                  itemCount: banks.length,
                  separatorBuilder: (_, __) => const SizedBox(height: 8),
                  itemBuilder: (context, i) {
                    final bank = banks[i];
                    final isSelected = _selectedBankCode == bank.hhsKod;

                    return Card(
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                        side: BorderSide(
                          color: isSelected
                              ? theme.colorScheme.primary
                              : Colors.grey.shade200,
                          width: isSelected ? 2 : 1,
                        ),
                      ),
                      child: ListTile(
                        contentPadding: const EdgeInsets.symmetric(
                          horizontal: 16,
                          vertical: 8,
                        ),
                        leading: CircleAvatar(
                          backgroundColor: theme.colorScheme.primary
                              .withOpacity(0.1),
                          child: Icon(
                            Icons.account_balance,
                            color: theme.colorScheme.primary,
                          ),
                        ),
                        title: Text(
                          bank.name,
                          style: theme.textTheme.titleSmall?.copyWith(
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                        trailing: isSelected
                            ? Icon(
                                Icons.check_circle,
                                color: theme.colorScheme.primary,
                              )
                            : null,
                        onTap: () =>
                            setState(() => _selectedBankCode = bank.hhsKod),
                      ),
                    );
                  },
                ),
              ),
            ),

            // İzin bilgisi
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(
                color: AppColors.info.withOpacity(0.08),
                borderRadius: BorderRadius.circular(12),
              ),
              child: Row(
                children: [
                  const Icon(
                    Icons.info_outline,
                    color: AppColors.info,
                    size: 20,
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      'Banka şifren sadece bankanın kendi sayfasına girilir. '
                      'FinCopilot şifreni görmez.',
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: AppColors.info,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 16),

            // Bağla butonu
            ElevatedButton(
              onPressed: _selectedBankCode != null && !_isLoading
                  ? _startConsent
                  : null,
              child: _isLoading
                  ? const SizedBox(
                      height: 20,
                      width: 20,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: Colors.white,
                      ),
                    )
                  : const Text('Bankaya Git ve Onayla'),
            ),
            const SizedBox(height: 8),
          ],
        ),
      ),
    );
  }
}
