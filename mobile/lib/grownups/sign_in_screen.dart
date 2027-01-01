import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/session.dart';
import '../l10n/words.dart';
import 'gate_screen.dart';
import 'grownups_page.dart';

/// Asks for the year of birth without saying why it matters, then says what is saved and opens Google's own window.
class SignInScreen extends StatefulWidget {
  const SignInScreen({super.key, required this.clientId, required this.onBack});

  final String clientId;
  final VoidCallback onBack;

  @override
  State<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends State<SignInScreen> {
  final _year = TextEditingController();
  bool _adult = false, _odd = false;

  @override
  void dispose() {
    _year.dispose();
    super.dispose();
  }

  void _check() {
    final (year, now) = (int.tryParse(_year.text) ?? 0, DateTime.now().year);
    if (year < now - 120 || year > now) return setState(() => _odd = true);
    // Only the year is asked, so the year in which someone turns 18 doesn't count yet.
    if (now - year > 18) return setState(() => _adult = true);
    context.read<SessionCubit>().tooYoung = true;
    _year.clear();
    setState(() => _odd = false);
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final session = context.watch<SessionCubit>();
    return GrownupsPage(
      title: words.signIn,
      onBack: widget.onBack,
      children: session.tooYoung
          ? [Text(words.tooYoung, style: text.bodyLarge)]
          : !_adult
          ? [
              NumberField(
                controller: _year,
                label: words.birthYear,
                trouble: _odd ? words.birthYearOdd : null,
                onDone: _check,
              ),
              FilledButton(onPressed: _check, child: Text(words.goOn)),
            ]
          : [
              Text(words.signInWhat, style: text.bodyLarge),
              FilledButton(
                onPressed: session.state.busy
                    ? null
                    : () => session.signIn(widget.clientId),
                child: Text(words.signInGoogle),
              ),
              if (session.state.busy)
                const Center(child: CircularProgressIndicator()),
              if (session.state.trouble case final trouble?)
                TroubleText(trouble),
            ],
    );
  }
}
