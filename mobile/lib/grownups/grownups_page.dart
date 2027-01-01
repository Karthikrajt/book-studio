import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/remote_settings.dart';
import '../data/session.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../shared/version.dart';
import 'downloads_screen.dart';
import 'sign_in_screen.dart';

/// The quiet frame of every grown-ups' screen: white, a way back, one column.
class GrownupsPage extends StatelessWidget {
  const GrownupsPage({
    super.key,
    required this.title,
    required this.onBack,
    required this.children,
  });

  final String title;
  final VoidCallback onBack;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => PopScope(
    canPop: false,
    onPopInvokedWithResult: (done, _) => done ? null : onBack(),
    child: Scaffold(
      body: SafeArea(
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: ListView(
              padding: const EdgeInsets.fromLTRB(24, 12, 24, 32),
              children: [
                Row(
                  children: [
                    IconButton(
                      onPressed: onBack,
                      tooltip: Words.of(context).back,
                      constraints: const BoxConstraints(
                        minWidth: touch,
                        minHeight: touch,
                      ),
                      icon: const Icon(Icons.arrow_back_rounded),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Semantics(
                        header: true,
                        child: Text(
                          title,
                          style: Theme.of(context).textTheme.headlineMedium,
                        ),
                      ),
                    ),
                  ],
                ),
                for (final child in children)
                  Padding(
                    padding: const EdgeInsets.only(top: 16),
                    child: child,
                  ),
              ],
            ),
          ),
        ),
      ),
    ),
  );
}

/// Behind the sum: the account, what is kept, and about the app.
class GrownupsScreen extends StatefulWidget {
  const GrownupsScreen({super.key});

  @override
  State<GrownupsScreen> createState() => _GrownupsScreenState();
}

class _GrownupsScreenState extends State<GrownupsScreen> {
  bool _signingIn = false, _downloads = false;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final session = context.watch<SessionCubit>();
    final clientId = context.select(
      (SettingsCubit s) => s.state.googleClientId,
    );
    if (_signingIn && !session.state.signedIn && clientId != null) {
      return SignInScreen(
        clientId: clientId,
        onBack: () => setState(() => _signingIn = false),
      );
    }

    if (_downloads) {
      return DownloadsScreen(onBack: () => setState(() => _downloads = false));
    }

    final busy = session.state.busy;
    return GrownupsPage(
      title: words.grownups,
      onBack: () => context.go('/'),
      children: [
        Text(words.account, style: text.titleLarge),
        if (session.state.name case final name?) ...[
          Text(words.signedInAs(name), style: text.bodyLarge),
          OutlinedButton(
            onPressed: busy ? null : session.signOut,
            child: Text(words.signOut),
          ),
          OutlinedButton(
            onPressed: busy ? null : () => session.signOut(everywhere: true),
            child: Text(words.signOutAll),
          ),
          if (clientId != null)
            TextButton(
              onPressed: busy ? null : () => _delete(session, clientId),
              style: TextButton.styleFrom(foregroundColor: Hue.danger),
              child: Text(words.deleteAccount),
            ),
        ] else ...[
          Text(words.noAccount, style: text.bodyLarge),
          if (clientId != null && !session.tooYoung)
            FilledButton(
              onPressed: () => setState(() => _signingIn = true),
              child: Text(words.signInGoogle),
            ),
        ],
        if (busy) const Center(child: CircularProgressIndicator()),
        if (session.state.trouble case final trouble?) TroubleText(trouble),
        const Divider(height: 24),
        OutlinedButton.icon(
          onPressed: () => setState(() => _downloads = true),
          icon: const Icon(Icons.download_rounded),
          label: Text(words.downloads),
        ),
        const Divider(height: 24),
        Text(words.privacy, style: text.titleLarge),
        Text(words.privacyText, style: text.bodyMedium),
        const Divider(height: 24),
        Text(words.about, style: text.titleLarge),
        Text(words.version(appVersion), style: text.bodyMedium),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton(
            onPressed: () => showLicensePage(
              context: context,
              applicationName: words.appName,
            ),
            child: Text(words.licences),
          ),
        ),
      ],
    );
  }

  Future<void> _delete(SessionCubit session, String clientId) async {
    final words = Words.of(context);
    final said = ScaffoldMessenger.of(context);
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(words.deleteAccount),
        content: SingleChildScrollView(child: Text(words.deleteAsk)),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: Text(words.keepIt),
          ),
          TextButton(
            onPressed: () => Navigator.pop(context, true),
            style: TextButton.styleFrom(foregroundColor: Hue.danger),
            child: Text(words.deleteYes),
          ),
        ],
      ),
    );
    if (sure == true && await session.delete(clientId)) {
      said.showSnackBar(SnackBar(content: Text(words.deleted)));
    }
  }
}

/// What went wrong, in one sentence that says what to do.
class TroubleText extends StatelessWidget {
  const TroubleText(this.trouble, {super.key});

  final Trouble trouble;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    return Semantics(
      liveRegion: true,
      child: Text(
        switch (trouble) {
          Trouble.noNetwork => words.troubleNetwork,
          Trouble.blocked => words.troubleBlocked,
          Trouble.passwordAccount => words.troublePassword,
          Trouble.off => words.troubleOff,
          Trouble.refused => words.troubleRefused,
          Trouble.update => words.updateNeeded,
          Trouble.wrongAccount => words.troubleWrongAccount,
        },
        style: Theme.of(context).textTheme.bodyLarge
            ?.copyWith(color: Hue.danger),
      ),
    );
  }
}
