import 'dart:math';

import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import 'grownups_page.dart';

/// A small sum stands before the grown-ups' area, so that little children don't get there by chance. It is no proof of age.
class GateScreen extends StatefulWidget {
  const GateScreen({super.key, this.random, this.onOpen});

  final Random? random;

  /// What the grown-up wants to do. Without it, their own area opens.
  final VoidCallback? onOpen;

  @override
  State<GateScreen> createState() => _GateScreenState();
}

class _GateScreenState extends State<GateScreen> {
  final _answer = TextEditingController();
  late final _random = widget.random ?? Random();
  late int _a = _number(), _b = _number();
  bool _open = false, _wrong = false;

  int _number() => 6 + _random.nextInt(4);

  @override
  void dispose() {
    _answer.dispose();
    super.dispose();
  }

  void _check() {
    _look();
    if (_open) widget.onOpen?.call();
  }

  void _look() => setState(() {
    _open = int.tryParse(_answer.text.trim()) == _a * _b;
    _wrong = !_open;
    _a = _number();
    _b = _number();
    _answer.clear();
  });

  @override
  Widget build(BuildContext context) {
    if (_open && widget.onOpen == null) return const GrownupsScreen();
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    return GrownupsPage(
      title: words.grownups,
      onBack: () =>
          widget.onOpen == null ? context.go('/') : Navigator.pop(context),
      children: [
        Text(words.gateAsk, style: text.bodyLarge),
        Text('$_a × $_b', style: text.headlineMedium),
        NumberField(
          controller: _answer,
          label: words.gateAnswer,
          trouble: _wrong ? words.gateWrong : null,
          onDone: _check,
        ),
        FilledButton(onPressed: _check, child: Text(words.goOn)),
      ],
    );
  }
}

/// True when a grown-up answered the sum.
Future<bool> askGrownup(BuildContext context) async =>
    await Navigator.of(context, rootNavigator: true).push<bool>(
      MaterialPageRoute(
        builder: (context) =>
            GateScreen(onOpen: () => Navigator.pop(context, true)),
      ),
    ) ??
    false;

class NumberField extends StatelessWidget {
  const NumberField({
    super.key,
    required this.controller,
    required this.label,
    required this.onDone,
    this.trouble,
  });

  final TextEditingController controller;
  final String label;
  final String? trouble;
  final VoidCallback onDone;

  @override
  Widget build(BuildContext context) => TextField(
    controller: controller,
    keyboardType: TextInputType.number,
    inputFormatters: [
      FilteringTextInputFormatter.digitsOnly,
      LengthLimitingTextInputFormatter(4),
    ],
    onSubmitted: (_) => onDone(),
    style: Theme.of(context).textTheme.titleLarge,
    decoration: InputDecoration(
      labelText: label,
      errorText: trouble,
      errorMaxLines: 3,
      border: const OutlineInputBorder(),
    ),
  );
}
