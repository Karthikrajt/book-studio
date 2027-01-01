import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/my_shelf.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import 'book_screen.dart';

/// The size of a story's words in each step.
const letterSizes = [20.0, 24.0, 30.0, 38.0];

/// Behind the letter button: the size of the words, and the book in another language. Answers with the other book's id.
Future<String?> showReaderSettings(BuildContext context, Book book) {
  final shelf = context.read<MyShelf>();
  return showModalBottomSheet<String>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Hue.paper,
    builder: (context) {
      final words = Words.of(context);
      final text = Theme.of(context).textTheme;
      return SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: 16,
            children: [
              Text(words.letterSize, style: text.titleLarge),
              ValueListenableBuilder(
                valueListenable: shelf.textSize,
                builder: (context, chosen, _) => Wrap(
                  spacing: 12,
                  runSpacing: 12,
                  children: [
                    for (final (step, size) in letterSizes.indexed)
                      Semantics(
                        button: true,
                        selected: step == chosen,
                        label: words.sizeStep(step + 1),
                        excludeSemantics: true,
                        onTap: () => shelf.setTextSize(step),
                        child: GestureDetector(
                          onTap: () => shelf.setTextSize(step),
                          child: Container(
                            width: 64,
                            height: 64,
                            alignment: Alignment.center,
                            decoration: BoxDecoration(
                              color: step == chosen ? Hue.line : Hue.sky,
                              borderRadius: BorderRadius.circular(16),
                            ),
                            child: Text(
                              'A',
                              textScaler: TextScaler.noScaling,
                              style: text.titleLarge?.copyWith(
                                fontSize: size,
                                color: step == chosen ? Hue.paper : Hue.line,
                              ),
                            ),
                          ),
                        ),
                      ),
                  ],
                ),
              ),
              if (book.languages.isNotEmpty) ...[
                Text(words.language, style: text.titleLarge),
                Wrap(
                  spacing: 12,
                  runSpacing: 12,
                  children: [
                    for (final MapEntry(:key, :value) in book.languages.entries)
                      FilledButton(
                        onPressed: () => Navigator.pop(context, value),
                        child: Text(languageName(key)),
                      ),
                  ],
                ),
              ],
              FilledButton(
                onPressed: () => Navigator.pop(context),
                style: FilledButton.styleFrom(
                  backgroundColor: Hue.sky,
                  foregroundColor: Hue.line,
                ),
                child: Text(words.done),
              ),
            ],
          ),
        ),
      );
    },
  );
}
