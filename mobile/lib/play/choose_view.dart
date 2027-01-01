import 'dart:async';
import 'dart:math';

import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import '../listen/ears.dart';
import '../look/look.dart';
import 'game.dart';
import 'looks.dart';
import 'rules.dart';

/// The words of a question.
String askedIn(Question question, Words words) => switch (question.ask) {
  Ask.own => question.about,
  Ask.count => words.askCount,
  Ask.missing => words.askMissing,
  Ask.sameLetter => words.askLetter(question.about),
  Ask.smallLetter => words.askSmall(question.about),
  Ask.nextLetter => words.askNext(question.about),
  Ask.shape => words.askShape(
    question.choices[question.right].shape!.label(words),
  ),
  Ask.color => words.askColor(
    question.choices[question.right].color!.label(words),
  ),
};

/// A question with two to five answers. A wrong one steps back, and the child tries again.
class ChooseView extends StatefulWidget {
  const ChooseView({
    super.key,
    required this.game,
    required this.play,
    required this.ears,
  });

  final Game game;
  final ChoosePlay play;
  final Ears ears;

  @override
  State<ChooseView> createState() => _ChooseViewState();
}

class _ChooseViewState extends State<ChooseView> {
  Timer? _next;

  @override
  void dispose() {
    _next?.cancel();
    super.dispose();
  }

  void _choose(int choice) {
    if (widget.play.answered || widget.play.wrong.contains(choice)) return;
    if (widget.play.choose(choice)) {
      unawaited(widget.ears.ding(Ding.right));
      _next = Timer(const Duration(milliseconds: 900), widget.play.next);
    } else {
      unawaited(widget.ears.ding(Ding.no));
    }
  }

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (context, space) {
      final wide = space.maxWidth > space.maxHeight;
      final now = widget.play.now;
      final figure = _figure(context, now);
      final answers = Center(
        child: SingleChildScrollView(
          child: _answers(context, now, space, wide),
        ),
      );
      return Column(
        children: [
          Expanded(
            child: figure == null
                ? answers
                : Flex(
                    direction: wide ? Axis.horizontal : Axis.vertical,
                    spacing: 16,
                    children: [
                      Expanded(child: Center(child: figure)),
                      if (wide) Expanded(child: answers) else answers,
                    ],
                  ),
          ),
          const SizedBox(height: 8),
          Text(
            Words.of(context).questionOf(
              min(widget.play.at + 1, widget.play.questions.length),
              widget.play.questions.length,
            ),
            style: Theme.of(context).textTheme.labelMedium,
          ),
        ],
      );
    },
  );

  Widget? _figure(BuildContext context, Question now) {
    final text = Theme.of(context).textTheme;
    Widget board(Widget child) => Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: Hue.paper,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: Hue.line, width: 3),
      ),
      child: child,
    );
    return switch (now.ask) {
      Ask.count => Semantics(
        // Said out loud it would be the answer, so each thing stands for itself.
        label: [
          for (var i = 0; i < now.count; i++)
            now.things.label(Words.of(context)),
        ].join(', '),
        excludeSemantics: true,
        child: board(
          LayoutBuilder(
            builder: (context, space) {
              var (across, side) = (1, 0.0);
              for (var n = 1; n <= now.count; n++) {
                final fits = min(
                  space.maxWidth / n,
                  space.maxHeight / (now.count / n).ceil(),
                );
                if (fits > side) (across, side) = (n, fits);
              }
              side = min(side, 96);
              return SizedBox(
                width: across * side + .1,
                child: Wrap(
                  alignment: WrapAlignment.center,
                  children: [
                    for (var i = 0; i < now.count; i++)
                      Padding(
                        padding: EdgeInsets.all(side * .08),
                        child: ShapePicture(
                          now.things,
                          Crayon.values[now.count % Crayon.values.length].color,
                          size: side * .84,
                        ),
                      ),
                  ],
                ),
              );
            },
          ),
        ),
      ),
      Ask.missing => board(
        FittedBox(
          child: Text(
            now.about,
            style: text.headlineMedium?.copyWith(fontSize: 44),
          ),
        ),
      ),
      Ask.sameLetter || Ask.smallLetter || Ask.nextLetter => board(
        FittedBox(
          child: SizedBox(
            height: 120,
            child: Center(
              child: Text(
                now.about,
                style: text.headlineMedium?.copyWith(fontSize: 96),
              ),
            ),
          ),
        ),
      ),
      Ask.own => switch (widget.game.questions[now.picture!].picture) {
        final picture? => AspectRatio(
          aspectRatio: picture.shape,
          child: ClipRRect(
            borderRadius: BorderRadius.circular(16),
            child: GamePicture(picture.large, fit: BoxFit.contain),
          ),
        ),
        null => null,
      },
      Ask.shape || Ask.color => null,
    };
  }

  Widget _answers(
    BuildContext context,
    Question now,
    BoxConstraints space,
    bool wide,
  ) {
    final words = Words.of(context);
    final long = now.choices.any((c) => (c.word?.length ?? 0) > 4);
    final room = wide && now.ask != Ask.shape && now.ask != Ask.color
        ? space.maxWidth / 2 - 8
        : space.maxWidth;
    final pictures = now.choices.first.shape != null;
    final side = pictures
        ? min(150.0, room / 2 - 12)
        : min(112.0, room / now.choices.length - 12);
    return Wrap(
      spacing: 12,
      runSpacing: 12,
      alignment: WrapAlignment.center,
      children: [
        for (final (i, choice) in now.choices.indexed)
          _answer(
            context,
            i,
            name: switch (choice) {
              Choice(:final word?) => word,
              Choice(:final shape?) when now.ask == Ask.shape => shape.label(
                words,
              ),
              _ => choice.color!.label(words),
            },
            child: switch (choice) {
              Choice(:final word?) when long => SizedBox(
                width: room - 44,
                child: Text(
                  word,
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.labelLarge,
                ),
              ),
              Choice(:final word?) => SizedBox.square(
                dimension: side - 30,
                child: FittedBox(
                  child: Text(
                    word,
                    style: Theme.of(context).textTheme.headlineMedium,
                  ),
                ),
              ),
              _ => ShapePicture(
                choice.shape!,
                choice.color!.color,
                size: side - 30,
              ),
            },
          ),
      ],
    );
  }

  Widget _answer(
    BuildContext context,
    int i, {
    required String name,
    required Widget child,
  }) {
    final play = widget.play;
    final wrong = play.wrong.contains(i);
    final right = play.answered && i == play.now.right;
    return Semantics(
      button: true,
      enabled: !wrong,
      label: name,
      excludeSemantics: true,
      onTap: () => _choose(i),
      child: GestureDetector(
        onTap: () => _choose(i),
        child: AnimatedOpacity(
          opacity: wrong ? .25 : 1,
          duration: const Duration(milliseconds: 250),
          child: Container(
            constraints: const BoxConstraints(
              minHeight: touch,
              minWidth: touch,
            ),
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: right ? Hue.yellow : Hue.paper,
              borderRadius: BorderRadius.circular(18),
              border: Border.all(
                color: right ? Hue.green : Hue.line,
                width: right ? 6 : 3,
              ),
            ),
            child: Center(widthFactor: 1, heightFactor: 1, child: child),
          ),
        ),
      ),
    );
  }
}
