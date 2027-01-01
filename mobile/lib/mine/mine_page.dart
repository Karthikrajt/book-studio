import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';

/// A screen of the child's own world that is opened from Mine: the way back, its name, and what is on it.
class MinePage extends StatelessWidget {
  const MinePage({super.key, required this.title, required this.children});

  final String title;

  /// Slivers, with nothing around them yet.
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: Part.mine.ground,
    body: SafeArea(
      child: CustomScrollView(
        slivers: [
          SliverPadding(
            padding: const EdgeInsets.all(8),
            sliver: SliverToBoxAdapter(
              child: Row(
                spacing: 12,
                children: [
                  RoundButton(
                    icon: Icons.arrow_back_rounded,
                    name: Words.of(context).back,
                    onPressed: () => context.canPop()
                        ? context.pop()
                        : context.go(Part.mine.path),
                  ),
                  Expanded(
                    child: Semantics(
                      header: true,
                      child: Text(
                        title,
                        style: Theme.of(context).textTheme.titleLarge,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
          for (final child in children)
            SliverPadding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 16),
              sliver: child,
            ),
        ],
      ),
    ),
  );
}

/// A quiet button on the pink ground.
class PaperButton extends StatelessWidget {
  const PaperButton({
    super.key,
    required this.icon,
    required this.label,
    required this.onPressed,
  });

  final IconData icon;
  final String label;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) => FilledButton.icon(
    onPressed: onPressed,
    style: FilledButton.styleFrom(
      backgroundColor: Hue.paper,
      foregroundColor: Hue.line,
    ),
    icon: Icon(icon),
    label: Text(label),
  );
}
