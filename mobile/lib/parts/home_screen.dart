import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';

/// The first screen. Its rows of books come with the library (K3); until then it says so.
class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    return CustomScrollView(
      slivers: [
        SliverToBoxAdapter(
          child: Container(
            color: Hue.sky,
            height: MediaQuery.sizeOf(context).height * .42,
            child: Stack(
              fit: StackFit.expand,
              children: [
                const ExcludeSemantics(
                  child: Image(
                    image: AssetImage('assets/pictures/ny-land.webp'),
                    fit: BoxFit.cover,
                    alignment: Alignment.bottomCenter,
                  ),
                ),
                const Align(
                  alignment: Alignment(.1, 1),
                  child: FractionallySizedBox(
                    heightFactor: .68,
                    child: ExcludeSemantics(
                      child: Image(
                        image: AssetImage('assets/pictures/brothers.webp'),
                      ),
                    ),
                  ),
                ),
                SafeArea(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Image.asset(
                          'assets/pictures/logo-emblem.webp',
                          width: 64,
                          semanticLabel: words.appName,
                        ),
                        IconButton.filled(
                          onPressed: () => context.go('/grown-ups'),
                          tooltip: words.grownups,
                          style: IconButton.styleFrom(
                            backgroundColor: Hue.paper,
                            foregroundColor: Hue.line,
                            fixedSize: const Size.square(touch),
                          ),
                          icon: const Icon(Icons.lock_rounded),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
        SliverPadding(
          padding:
              const EdgeInsets.all(24) +
              EdgeInsets.only(bottom: MediaQuery.paddingOf(context).bottom),
          sliver: SliverList.list(
            children: [
              if (context.select((SettingsCubit s) => s.state.updateNeeded))
                const _UpdateNote(),
              Semantics(
                header: true,
                child: Text(words.hello, style: text.headlineMedium),
              ),
              const SizedBox(height: 8),
              Text(words.homeEmpty, style: text.bodyLarge),
            ],
          ),
        ),
      ],
    );
  }
}

/// The owner asks for a newer app. What is on the phone still opens, so this is a note and not a wall.
class _UpdateNote extends StatelessWidget {
  const _UpdateNote();

  @override
  Widget build(BuildContext context) => Container(
    margin: const EdgeInsets.only(bottom: 24),
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: Hue.yellow,
      borderRadius: BorderRadius.circular(16),
    ),
    child: Text(
      Words.of(context).updateNeeded,
      style: Theme.of(context).textTheme.bodyLarge,
    ),
  );
}
