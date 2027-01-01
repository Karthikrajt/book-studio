import 'package:material_ui/material_ui.dart';

import '../draw/artwork_sync.dart';
import '../l10n/words.dart';
import '../look/look.dart';

/// A child chooses a name and never types one, so no child's own name ends up on the server.
const _names = [
  'sun', 'moon', 'star', 'rainbow', 'flower', 'tree', 'garden', 'house', //
  'boat', 'car', 'train', 'rocket', 'fish', 'bird', 'butterfly', 'elephant',
  'cat', 'dog', 'lion', 'family', 'friends', 'birthday', 'festival', 'sea',
  'forest', 'night',
];
const _word = 'w:';

/// The name of a picture in the language of the phone. A page of a book keeps the page's own.
String nameOf(Words words, String name) {
  if (name.startsWith(ArtworkSync.copy)) {
    return words.secondOf(
      nameOf(words, name.substring(ArtworkSync.copy.length)),
    );
  }
  return switch (name) {
    '' => words.thing(''),
    _ when name.startsWith(_word) => words.thing(name.substring(_word.length)),
    _ => name,
  };
}

Future<String?> chooseName(BuildContext context) {
  final words = Words.of(context);
  return showModalBottomSheet<String>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Hue.paper,
    builder: (context) => FractionallySizedBox(
      heightFactor: .8,
      child: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            spacing: 16,
            children: [
              Semantics(
                header: true,
                child: Text(
                  words.giveName,
                  style: Theme.of(context).textTheme.titleLarge,
                ),
              ),
              Wrap(
                alignment: WrapAlignment.center,
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final name in _names)
                    FilledButton(
                      onPressed: () => Navigator.pop(context, '$_word$name'),
                      style: FilledButton.styleFrom(
                        backgroundColor: Hue.rose,
                        foregroundColor: Hue.line,
                      ),
                      child: Text(words.thing(name)),
                    ),
                ],
              ),
            ],
          ),
        ),
      ),
    ),
  );
}
