import 'dart:async';
import 'dart:math';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/library.dart';
import '../data/pictures.dart';
import '../l10n/words.dart';
import '../look/look.dart';

/// A page's picture in its own shape, from the first moment on, so nothing jumps when it arrives. It may move once, and places
/// on it answer a touch.
class PictureOfPage extends StatefulWidget {
  const PictureOfPage({super.key, required this.page, this.onGo});

  final BookPage page;

  /// A spot leads to this page, counted from 1.
  final ValueChanged<int>? onGo;

  @override
  State<PictureOfPage> createState() => _PictureOfPageState();
}

class _PictureOfPageState extends State<PictureOfPage>
    with TickerProviderStateMixin {
  int _tries = 0;
  Spot? _touched;
  final _done = <Spot>{};
  bool _hint = false;
  Timer? _quiet;
  late final _motion = AnimationController(
    vsync: this,
    duration: const Duration(seconds: 7),
  );
  late final _jump = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 700),
  );

  BookPage get _page => widget.page;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_page.motion != null &&
        _motion.isDismissed &&
        !MediaQuery.disableAnimationsOf(context)) {
      _motion.forward();
    }
    if (_page.spots.isNotEmpty) {
      // After a quiet moment one place shows itself, once.
      _quiet ??= Timer(const Duration(seconds: 4), () {
        if (mounted && _done.isEmpty) setState(() => _hint = true);
      });
    }
  }

  @override
  void dispose() {
    _quiet?.cancel();
    _motion.dispose();
    _jump.dispose();
    super.dispose();
  }

  void _touch(Spot spot) {
    setState(() {
      _hint = false;
      _done.add(spot);
      _touched = spot;
    });
    if (spot.kind == SpotKind.go) {
      widget.onGo?.call(spot.page!);
    } else if (!MediaQuery.disableAnimationsOf(context)) {
      _jump.forward(from: 0);
    }
  }

  @override
  Widget build(BuildContext context) => AspectRatio(
    aspectRatio: _page.picture.shape,
    child: LayoutBuilder(
      builder: (context, space) {
        final size = space.biggest;
        return ClipRect(
          child: Stack(
            fit: StackFit.expand,
            children: [
              AnimatedBuilder(
                animation: _motion,
                builder: (context, child) => Transform(
                  alignment: Alignment.center,
                  transform: _moved(size),
                  child: child,
                ),
                child: _picture(context),
              ),
              if (_touched case final spot? when spot.kind != SpotKind.go)
                _jumping(spot, size),
              for (final spot in _page.spots) _place(spot, size),
              if (_touched case final spot?) ?_bubble(context, spot, size),
            ],
          ),
        );
      },
    ),
  );

  Matrix4 _moved(Size size) {
    final t = _motion.value;
    // Two and a half waves that die away, so the picture rests where it belongs.
    final wave = sin(t * 5 * pi) * (1 - t);
    return switch (_page.motion) {
      'float' => Matrix4.translationValues(0, wave * size.height * .02, 0),
      'drift' => Matrix4.translationValues(wave * size.width * .025, 0, 0),
      'wiggle' => Matrix4.rotationZ(wave * .025),
      'grow' => Matrix4.diagonal3Values(
        1 + sin(t * pi) * .06,
        1 + sin(t * pi) * .06,
        1,
      ),
      _ => Matrix4.identity(),
    };
  }

  Widget _picture(BuildContext context) => Image(
    key: ValueKey(_tries),
    image: BookPicture(context.read<Library>().pictures, _page.picture.large),
    fit: BoxFit.contain,
    filterQuality: FilterQuality.medium,
    semanticLabel:
        _page.heading ?? Words.of(context).pictureOfPage(_page.number),
    frameBuilder: (context, child, frame, _) =>
        frame == null ? const ColoredBox(color: Hue.sky) : child,
    errorBuilder: (context, _, _) => ColoredBox(
      color: Hue.sky,
      child: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: Column(
            spacing: 12,
            children: [
              Text(
                Words.of(context).pictureMissing,
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.bodyLarge,
              ),
              FilledButton.icon(
                onPressed: () => setState(() => _tries++),
                icon: const Icon(Icons.refresh_rounded),
                label: Text(Words.of(context).tryAgain),
              ),
            ],
          ),
        ),
      ),
    ),
  );

  /// The round piece of the picture under the finger comes forward and goes back.
  Widget _jumping(Spot spot, Size size) {
    final r = spot.r * size.width;
    final middle = Offset(spot.x * size.width, spot.y * size.height);
    return IgnorePointer(
      child: AnimatedBuilder(
        animation: _jump,
        builder: (context, child) => _jump.isAnimating
            ? Transform.scale(
                scale: 1 + sin(_jump.value * pi) * .35,
                origin: middle - size.center(Offset.zero),
                child: child,
              )
            : const SizedBox(),
        child: ClipPath(
          clipper: _Round(Rect.fromCircle(center: middle, radius: r)),
          child: ExcludeSemantics(
            child: Image(
              image: BookPicture(
                context.read<Library>().pictures,
                _page.picture.large,
              ),
              fit: BoxFit.contain,
              errorBuilder: (_, _, _) => const SizedBox(),
            ),
          ),
        ),
      ),
    );
  }

  Widget _place(Spot spot, Size size) {
    final wide = max(spot.r * 2 * size.width, touch);
    final found = spot.kind == SpotKind.find && _done.contains(spot);
    final shows = found || (_hint && spot == _page.spots.first);
    return Positioned(
      left: spot.x * size.width - wide / 2,
      top: spot.y * size.height - wide / 2,
      width: wide,
      height: wide,
      child: Semantics(
        button: true,
        label: spot.label,
        excludeSemantics: true,
        onTap: () => _touch(spot),
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: () => _touch(spot),
          child: AnimatedOpacity(
            opacity: shows ? 1 : 0,
            duration: const Duration(milliseconds: 400),
            child: DecoratedBox(
              decoration: BoxDecoration(
                shape: BoxShape.circle,
                border: Border.all(color: Hue.yellow, width: 6),
              ),
              child: found
                  ? const Align(
                      alignment: Alignment.topRight,
                      child: Icon(Icons.star_rounded, color: Hue.yellow),
                    )
                  : null,
            ),
          ),
        ),
      ),
    );
  }

  /// What somebody says, on the other half of the picture, so it never hides who says it.
  Widget? _bubble(BuildContext context, Spot spot, Size size) {
    final says = switch (spot.kind) {
      SpotKind.speak => spot.say,
      SpotKind.find => Words.of(context).found(spot.label),
      _ => null,
    };
    if (says == null) return null;
    return Align(
      alignment: spot.y < .5 ? Alignment.bottomCenter : Alignment.topCenter,
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: GestureDetector(
          onTap: () => setState(() => _touched = null),
          child: Container(
            constraints: BoxConstraints(maxHeight: size.height * .48),
            padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
            decoration: BoxDecoration(
              color: Hue.paper,
              borderRadius: BorderRadius.circular(24),
              border: Border.all(color: Hue.line, width: 3),
            ),
            child: SingleChildScrollView(
              child: Semantics(
                liveRegion: true,
                child: Text(
                  says,
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.titleLarge,
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Round extends CustomClipper<Path> {
  const _Round(this.place);

  final Rect place;

  @override
  Path getClip(Size size) => Path()..addOval(place);

  @override
  bool shouldReclip(_Round old) => old.place != place;
}
