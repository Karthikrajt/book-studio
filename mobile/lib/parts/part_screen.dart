import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../l10n/words.dart';
import 'part.dart';

/// A part of the app that has nothing in it yet: one of the children, one sentence and the way home.
class PartScreen extends StatelessWidget {
  const PartScreen({super.key, required this.part});

  final Part part;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    return ColoredBox(
      color: part.ground,
      child: SafeArea(
        child: LayoutBuilder(
          builder: (context, space) => SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: BoxConstraints(minHeight: space.maxHeight - 48),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Semantics(
                    header: true,
                    child: Text(
                      part.title(words),
                      style: text.headlineMedium?.copyWith(
                        color: part.onGround,
                      ),
                    ),
                  ),
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 24),
                    child: ExcludeSemantics(
                      child: Image.asset(
                        part.child,
                        height: space.maxHeight * .42,
                      ),
                    ),
                  ),
                  Column(
                    children: [
                      Text(
                        part.empty(words),
                        textAlign: TextAlign.center,
                        style: text.bodyLarge?.copyWith(color: part.onGround),
                      ),
                      const SizedBox(height: 16),
                      FilledButton.icon(
                        onPressed: () => context.go('/'),
                        style: FilledButton.styleFrom(
                          backgroundColor: part.crayon,
                          foregroundColor: part.onCrayon,
                        ),
                        icon: const Icon(Icons.home_rounded),
                        label: Text(words.goHome),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
