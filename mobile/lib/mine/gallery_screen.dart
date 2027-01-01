import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../data/database.dart';
import '../data/library.dart';
import '../draw/artworks.dart';
import '../draw/canvas_screen.dart';
import '../draw/pages_screen.dart';
import '../draw/painting.dart';
import '../draw/areas.dart';
import '../grownups/gate_screen.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'mine_page.dart';
import 'names.dart';
import 'work_tile.dart';

enum _Which { all, hearts, begun, bin }

/// Every picture the child made.
class GalleryScreen extends StatefulWidget {
  const GalleryScreen({super.key});

  @override
  State<GalleryScreen> createState() => _GalleryScreenState();
}

class _GalleryScreenState extends State<GalleryScreen> {
  _Which _which = _Which.all;

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final works = context.watch<Artworks>();
    final shown = switch (_which) {
      _Which.all => works.state,
      _Which.hearts => [...works.state.where((a) => a.heart)],
      _Which.begun => [...works.state.where((a) => !a.finished)],
      _Which.bin => works.bin,
    };
    final note = switch (_which) {
      _Which.bin => shown.isEmpty ? words.binEmpty : words.binDays,
      _ when works.state.isEmpty => words.mineEmpty,
      _ => shown.isEmpty ? words.noneHere : null,
    };
    return MinePage(
      title: words.myPictures,
      children: [
        SliverToBoxAdapter(
          child: Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              for (final (which, icon, name) in [
                (_Which.all, Icons.grid_view_rounded, words.picturesAll),
                (_Which.hearts, Icons.favorite_rounded, words.picturesHearts),
                (_Which.begun, Icons.brush_rounded, words.picturesBegun),
                (_Which.bin, Icons.delete_rounded, words.picturesBin),
              ])
                Semantics(
                  selected: which == _which,
                  child: FilledButton.icon(
                    onPressed: () => setState(() => _which = which),
                    style: FilledButton.styleFrom(
                      backgroundColor: which == _which
                          ? Part.mine.crayon
                          : Hue.paper,
                      foregroundColor: which == _which
                          ? Part.mine.onCrayon
                          : Hue.line,
                      padding: const EdgeInsets.symmetric(horizontal: 16),
                    ),
                    icon: Icon(icon),
                    label: Text(name),
                  ),
                ),
            ],
          ),
        ),
        if (note != null)
          SliverToBoxAdapter(
            child: Text(note, style: Theme.of(context).textTheme.bodyLarge),
          ),
        SliverGrid.builder(
          gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(
            maxCrossAxisExtent: 200,
            childAspectRatio: .75,
            mainAxisSpacing: 16,
            crossAxisSpacing: 16,
          ),
          itemCount: shown.length,
          itemBuilder: (context, i) => WorkTile(
            key: ValueKey(shown[i].id),
            work: shown[i],
            onTap: () => context.push('/picture/${shown[i].id}'),
          ),
        ),
      ],
    );
  }
}

/// One picture, large, and everything that can be done with it.
class PictureScreen extends StatefulWidget {
  const PictureScreen({
    super.key,
    required this.id,
    this.savePhoto = saveToPhotos,
  });

  final String id;
  final SavePhoto savePhoto;

  @override
  State<PictureScreen> createState() => _PictureScreenState();
}

class _PictureScreenState extends State<PictureScreen> {
  bool _busy = false;
  bool? _worked;

  Future<void> _photo(Artwork work) async {
    // Only a grown-up decides what goes out of the app.
    if (!await askGrownup(context) || !mounted) return;
    final (works, box) = (
      context.read<Artworks>(),
      context.read<Library>().pictures,
    );
    setState(() => _busy = true);
    try {
      final kept = (await works.open(work.id))!;
      ui.Image? lines;
      Areas? areas;
      if (kept.sheet case Sheet(lines: final drawing?, map: final map?)) {
        final codec = await ui.instantiateImageCodec(await box.read(drawing));
        lines = (await codec.getNextFrame()).image;
        areas = await Areas.read(await box.read(map));
      }
      final painting = Painting(
        width: kept.sheet.width,
        height: kept.sheet.height,
        lines: lines,
        areas: areas,
        steps: kept.steps,
      );
      final Uint8List png;
      try {
        await painting.open();
        png = await painting.toPng();
      } finally {
        painting.dispose();
      }
      await widget.savePhoto(
        png,
        'book-studio-kids-${DateTime.now().millisecondsSinceEpoch}',
      );
      _worked = true;
    } on Object catch (_) {
      _worked = false;
    }
    if (mounted) setState(() => _busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final text = Theme.of(context).textTheme;
    final works = context.watch<Artworks>();
    final work =
        works.find(widget.id) ??
        works.bin.where((a) => a.id == widget.id).firstOrNull;
    if (work == null) {
      return MinePage(
        title: words.myPictures,
        children: [
          SliverToBoxAdapter(
            child: Text(words.pictureGone, style: text.bodyLarge),
          ),
        ],
      );
    }
    final name = nameOf(words, work.name);
    return MinePage(
      title: name,
      children: [
        SliverToBoxAdapter(
          child: Semantics(
            image: true,
            label: name,
            child: SizedBox(
              height: MediaQuery.sizeOf(context).height * .5,
              child: OwnPicture(
                key: ValueKey((work.id, work.changedAt)),
                work: work,
              ),
            ),
          ),
        ),
        SliverToBoxAdapter(
          child: Column(
            spacing: 12,
            children: work.deletedAt != null
                ? [
                    Text(
                      words.binDays,
                      textAlign: TextAlign.center,
                      style: text.bodyLarge,
                    ),
                    FilledButton.icon(
                      onPressed: () => works.throwAway(work.id, away: false),
                      icon: const Icon(Icons.restore_from_trash_rounded),
                      label: Text(words.bringBack),
                    ),
                  ]
                : [
                    FilledButton.icon(
                      onPressed: () => context.push('/draw/${work.id}'),
                      style: FilledButton.styleFrom(
                        backgroundColor: Part.mine.crayon,
                        foregroundColor: Part.mine.onCrayon,
                      ),
                      icon: const Icon(Icons.brush_rounded),
                      label: Text(
                        work.book == null
                            ? words.goOnDrawing
                            : words.goOnColouring,
                      ),
                    ),
                    Wrap(
                      alignment: WrapAlignment.center,
                      spacing: 12,
                      runSpacing: 12,
                      children: [
                        PaperButton(
                          icon: work.heart
                              ? Icons.favorite_rounded
                              : Icons.favorite_border_rounded,
                          label: work.heart ? words.heartOff : words.heartOn,
                          onPressed: () => works.setHeart(work.id, !work.heart),
                        ),
                        PaperButton(
                          icon: Icons.label_rounded,
                          label: words.giveName,
                          onPressed: () async {
                            final name = await chooseName(context);
                            if (name != null) {
                              await works.rename(work.id, name);
                            }
                          },
                        ),
                        if (_worked != true)
                          PaperButton(
                            icon: Icons.lock_rounded,
                            label: words.savePicture,
                            onPressed: _busy ? null : () => _photo(work),
                          ),
                        PaperButton(
                          icon: Icons.delete_rounded,
                          label: words.intoBin,
                          onPressed: () => works.throwAway(work.id),
                        ),
                      ],
                    ),
                    if (_worked case final worked?)
                      Semantics(
                        liveRegion: true,
                        child: Text(
                          worked ? words.savedPicture : words.savePictureFailed,
                          textAlign: TextAlign.center,
                          style: text.bodyLarge,
                        ),
                      ),
                  ],
          ),
        ),
      ],
    );
  }
}
