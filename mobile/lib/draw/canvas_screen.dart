import 'dart:async';
import 'dart:math';
import 'dart:ui' as ui;

import 'package:flutter/foundation.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:gal/gal.dart';
import 'package:material_ui/material_ui.dart';

import '../books/book_screen.dart';
import '../books/shelf.dart';
import '../data/library.dart';
import '../mine/names.dart';
import '../data/my_shelf.dart';
import '../grownups/gate_screen.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../parts/part.dart';
import 'areas.dart';
import 'art.dart';
import 'artworks.dart';
import 'painting.dart';
import 'paper.dart';
import 'starters.dart';
import 'steps.dart';
import 'tools.dart';

/// Where a finished picture goes when a grown-up wants it among the photos. Tests have another place.
typedef SavePhoto = Future<void> Function(Uint8List png, String name);
Future<void> saveToPhotos(Uint8List png, String name) =>
    Gal.putImageBytes(png, name: name);

/// Colouring a page of a book, or drawing on a free sheet: the paper, the tools, colours. It saves by itself.
class CanvasScreen extends StatefulWidget {
  const CanvasScreen({
    super.key,
    required String this.book,
    required int this.page,
    this.savePhoto = saveToPhotos,
  }) : work = null,
       starter = null;

  /// Goes on with this picture, whatever it was made on.
  const CanvasScreen.again({
    super.key,
    required String this.work,
    this.savePhoto = saveToPhotos,
  }) : book = null,
       page = null,
       starter = null;

  /// A new free drawing.
  const CanvasScreen.free({
    super.key,
    required Starter this.starter,
    this.savePhoto = saveToPhotos,
  }) : book = null,
       page = null,
       work = null;

  final String? book, work;

  /// Counted from 1.
  final int? page;
  final Starter? starter;
  final SavePhoto savePhoto;

  @override
  State<CanvasScreen> createState() => _CanvasScreenState();
}

class _CanvasScreenState extends State<CanvasScreen> {
  late final _works = context.read<Artworks>();
  late final _before = switch (widget) {
    CanvasScreen(:final work?) => _works.find(work),
    CanvasScreen(:final book?, :final page?) => _works.of(book, page),
    _ => null,
  };
  late final String _id = _before?.id ?? Artworks.newId();
  late final _bookId = widget.book ?? _before?.book;
  late final _page = widget.page ?? _before?.page;
  late final OneBook? _book = switch (_bookId) {
    final id? => context.read<Library>().book(id)..refresh(),
    null => null,
  };

  /// Colours from a book, or a free drawing from the child's own world.
  late final _part = _bookId == null ? Part.mine : Part.colour;
  late final _life = AppLifecycleListener(onHide: _save);

  Painting? _painting;
  Sheet? _sheet;
  String _name = '';
  bool _opening = false, _stuck = false, _done = false, _trouble = false;
  Timer? _soon;
  int _saved = 0;
  Future<void> _saving = Future.value();

  Tool _tool = Tool.fill;
  Color _color = const Color(0xFFE23B3B);
  int _size = 2;
  bool _sizes = false;
  Sticker _sticker = Sticker.brothers;
  Stamp _stamp = Stamp.star;
  int _artSize = 2;

  @override
  void initState() {
    super.initState();
    _life;
    _book;
    _works.held.add(_id);
    _open();
  }

  /// A picture that was begun opens from the phone, whatever has become of its book. A new one needs the book's page.
  Future<void> _open() async {
    if (_opening) return;
    _opening = true;
    if (_stuck) setState(() => _stuck = false);
    final pictures = context.read<Library>().pictures;
    Painting? painting;
    try {
      final kept = _before == null ? null : await _works.open(_id);
      var sheet = kept?.sheet;
      _name = _before?.name ?? '';
      var steps = kept?.steps;
      if (widget.starter case final starter?) {
        sheet = starterSheet;
        steps = starter.steps;
      }
      if (sheet == null) {
        final what = _book?.state.what ?? await _bookComes();
        final page = what?.pages.where((p) => p.number == _page).firstOrNull;
        if (page?.drawing case final drawing?) {
          sheet = Sheet(
            width: drawing.width,
            height: drawing.height,
            lines: drawing.lines,
            map: drawing.map,
          );
          _name = page?.heading ?? what!.name;
        }
      }
      if (sheet != null) {
        ui.Image? drawing;
        Areas? areas;
        if (sheet case Sheet(lines: final lines?, map: final map?)) {
          final files = await (pictures.read(lines), pictures.read(map)).wait;
          final codec = await ui.instantiateImageCodec(files.$1);
          drawing = (await codec.getNextFrame()).image;
          areas = await Areas.read(files.$2);
        }
        painting = Painting(
          width: sheet.width,
          height: sheet.height,
          lines: drawing,
          areas: areas,
          steps: steps ?? const [],
        );
        await painting.open();
        _sheet = sheet;
      }
    } on Object catch (_) {
      // No network, or a damaged file. The child can try again.
      painting?.dispose();
      painting = null;
    }
    _opening = false;
    if (!mounted) return painting?.dispose();
    setState(() {
      _painting = painting?..addListener(_changed);
      _stuck = painting == null;
    });
  }

  Future<Book?> _bookComes() async {
    await _book?.refresh();
    return _book?.state.what;
  }

  void _changed() {
    if (_painting!.changes == _saved) return;
    _soon?.cancel();
    _soon = Timer(const Duration(milliseconds: 1500), _save);
  }

  Future<void> _save({bool? finished}) =>
      _saving = _saving.then((_) => _saveNow(finished));

  Future<void> _saveNow(bool? finished) async {
    _soon?.cancel();
    final painting = _painting;
    final sheet = _sheet;
    if (painting == null || sheet == null) return;
    final changes = painting.changes;
    if (changes == _saved && finished == null) return;
    try {
      final thumb = await painting.toPng(wide: 400);
      await _works.save(
        _id,
        KeptPicture(sheet, painting.steps),
        thumb: thumb,
        book: _bookId,
        page: _page,
        name: _name,
        finished: finished,
      );
      _saved = changes;
      if (_trouble && mounted) setState(() => _trouble = false);
    } on Exception {
      if (mounted) setState(() => _trouble = true);
    }
  }

  @override
  void dispose() {
    _life.dispose();
    _soon?.cancel();
    final painting = _painting;
    // What was done last is saved before the picture is let go.
    unawaited(
      _save().whenComplete(() {
        _works.held.remove(_id);
        painting?.dispose();
      }),
    );
    _book?.close();
    super.dispose();
  }

  Future<void> _ready() async {
    if (_before == null && _saved == 0 && !_painting!.canUndo) {
      return leave(context, _part); // Nothing was made.
    }
    await _save(finished: true);
    if (!mounted) return;
    setState(() => _done = true);
    if (_book?.state.what case final what?) {
      unawaited(context.read<MyShelf>().opened(what));
    }
  }

  @override
  Widget build(BuildContext context) {
    final words = Words.of(context);
    final painting = _painting;
    return Scaffold(
      backgroundColor: _part.ground,
      body: SafeArea(
        child: switch (painting) {
          null => Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Padding(padding: const EdgeInsets.all(8), child: _back(words)),
              if (_stuck)
                Padding(
                  padding: const EdgeInsets.all(24),
                  child: OfflineNote(text: words.pageNotHere, onTry: _open),
                ),
            ],
          ),
          _ when _done => _WellDone(
            painting: painting,
            part: _part,
            name: nameOf(words, _name),
            onName: _bookId == null ? _rename : null,
            savePhoto: widget.savePhoto,
            trouble: _trouble,
            onGoOn: () => setState(() => _done = false),
            onMore: () => leave(context, _part),
          ),
          _ => LayoutBuilder(
            builder: (context, space) => space.maxWidth > space.maxHeight
                ? _wide(words, painting)
                : _tall(words, painting),
          ),
        },
      ),
    );
  }

  Future<void> _rename() async {
    final name = await chooseName(context);
    if (name == null || !mounted) return;
    setState(() => _name = name);
    await _works.rename(_id, name);
  }

  Widget _back(Words words) => RoundButton(
    icon: Icons.arrow_back_rounded,
    name: words.back,
    onPressed: () => leave(context, _part),
  );

  /// Back, undo, do again, start again, done.
  List<Widget> _top(Words words, Painting painting) => [
    _back(words),
    ListenableBuilder(
      listenable: painting,
      builder: (context, _) => Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          for (final (icon, name, what) in [
            (
              Icons.undo_rounded,
              words.undo,
              painting.canUndo ? painting.undo : null,
            ),
            (
              Icons.redo_rounded,
              words.redo,
              painting.canRedo ? painting.redo : null,
            ),
            (
              Icons.delete_outline_rounded,
              words.startAgain,
              painting.isEmpty ? null : () => _startAgain(painting),
            ),
          ])
            IconButton(
              onPressed: what,
              tooltip: name,
              color: Hue.line,
              disabledColor: Hue.line.withValues(alpha: .3),
              constraints: const BoxConstraints(
                minWidth: touch,
                minHeight: touch,
              ),
              icon: Icon(icon, size: 30),
            ),
        ],
      ),
    ),
    IconButton.filled(
      onPressed: _ready,
      tooltip: words.pictureDone,
      style: IconButton.styleFrom(
        backgroundColor: Hue.green,
        foregroundColor: Hue.paper,
        fixedSize: const Size.square(touch),
      ),
      icon: const Icon(Icons.check_rounded, size: 32),
    ),
  ];

  Widget _paper(Words words, Painting painting) => Column(
    children: [
      Expanded(
        child: Paper(
          painting: painting,
          hold: Hold(
            brush: _tool.draws,
            color: _color,
            size: lineSizes[_size],
            put: switch (_tool) {
              Tool.sticker => (at) => StickerStep(
                _sticker,
                artSizes[_artSize],
                at,
              ),
              Tool.stamp => (at) => StampStep(
                _stamp,
                _color,
                artSizes[_artSize],
                at,
              ),
              _ => null,
            },
          ),
        ),
      ),
      if (_trouble)
        Padding(
          padding: const EdgeInsets.all(8),
          child: Semantics(
            liveRegion: true,
            child: Text(
              words.saveTrouble,
              style: Theme.of(context).textTheme.bodyMedium
                  ?.copyWith(color: Hue.danger),
            ),
          ),
        ),
    ],
  );

  /// A second touch on the tool that is held shows its five widths.
  List<Widget> _tools(Words words, Painting painting) => [
    if (_sizes && _tool.draws != null) ...[
      for (final (i, size) in lineSizes.indexed)
        Take(
          name: words.lineSize(i + 1),
          held: i == _size,
          onTap: () => setState(() {
            _size = i;
            _sizes = false;
          }),
          child: CircleAvatar(
            radius: 4 + size / 9,
            backgroundColor: _tool == Tool.rubber ? Hue.line : _color,
          ),
        ),
    ] else ...[
      for (final tool in Tool.values)
        if (_bookId == null || !tool.onlyFree)
          Take(
            name: tool.label(words),
            held: tool == _tool,
            color: tool == _tool ? _part.crayon : Hue.paper,
            onTap: () {
              setState(() {
                _sizes = tool == _tool && tool.draws != null;
                _tool = tool;
              });
              if (tool.onlyFree) _choose(words, tool);
            },
            child: Icon(
              tool.icon,
              color: tool == _tool ? _part.onCrayon : Hue.line,
              size: 26,
            ),
          ),
      if (_bookId == null)
        Take(
          name: words.toolGround,
          held: false,
          onTap: () async {
            final ground = await chooseArt<Ground>(
              context,
              title: words.toolGround,
              shape: .8,
              all: [
                for (final art in Ground.values)
                  (art, words.thing(art.name), ArtPainter(art)),
              ],
            );
            if (ground != null) await painting.add(GroundStep(ground));
          },
          child: const Icon(Icons.landscape_rounded, color: Hue.line, size: 26),
        ),
    ],
  ];

  Future<void> _choose(Words words, Tool tool) async {
    await Future.wait([for (final art in Sticker.values) art.load()]);
    if (!mounted) return;
    final art = await chooseArt<Enum>(
      context,
      title: tool.label(words),
      size: _artSize,
      onSize: (size) => _artSize = size,
      all: [
        for (final Enum art
            in tool == Tool.sticker ? Sticker.values : Stamp.values)
          (art, words.thing(art.name), ArtPainter(art, color: _color)),
      ],
    );
    if (!mounted) return;
    setState(() {
      if (art is Sticker) _sticker = art;
      if (art is Stamp) _stamp = art;
    });
  }

  List<Widget> _colors(Words words) {
    final ready = readyColors(words);
    return [
      for (final (color, name) in ready)
        Take(
          name: name,
          held: color == _color,
          color: color,
          onTap: () => _take(color),
          child: null,
        ),
      Take(
        name: words.otherColour,
        held: !ready.any((c) => c.$1 == _color),
        color: ready.any((c) => c.$1 == _color) ? Hue.paper : _color,
        onTap: () async {
          final mixed = await mixColor(context, _color);
          if (mixed != null && mounted) _take(mixed);
        },
        child: const Icon(Icons.palette_rounded, color: Hue.line, size: 26),
      ),
    ];
  }

  void _take(Color color) => setState(() {
    _color = color;
    _sizes = false;
    // A new colour is wanted on the paper, and neither the rubber nor a sticker has one.
    if (_tool == Tool.rubber || _tool == Tool.sticker) _tool = Tool.brush;
  });

  Widget _tall(Words words, Painting painting) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.all(8),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: _top(words, painting),
        ),
      ),
      Expanded(
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 8),
          child: _paper(words, painting),
        ),
      ),
      const SizedBox(height: 8),
      LayoutBuilder(
        builder: (context, space) => SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: ConstrainedBox(
            constraints: BoxConstraints(minWidth: space.maxWidth),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceEvenly,
              children: _tools(words, painting),
            ),
          ),
        ),
      ),
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        padding: const EdgeInsets.fromLTRB(8, 4, 8, 12),
        child: Row(children: _colors(words)),
      ),
    ],
  );

  /// Tools left, colours right: a tablet, or a phone on its side.
  Widget _wide(Words words, Painting painting) {
    final top = _top(words, painting);
    return Padding(
      padding: const EdgeInsets.all(8),
      child: Row(
        spacing: 8,
        children: [
          SizedBox(
            width: touch,
            child: Column(
              children: [
                top.first,
                const SizedBox(height: 8),
                Expanded(
                  child: SingleChildScrollView(
                    child: Column(children: _tools(words, painting)),
                  ),
                ),
              ],
            ),
          ),
          Expanded(child: _paper(words, painting)),
          Column(
            children: [
              Row(children: top.sublist(1)),
              const SizedBox(height: 8),
              Expanded(
                child: SingleChildScrollView(
                  child: SizedBox(
                    width: touch * 4,
                    child: Wrap(children: _colors(words)),
                  ),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }

  Future<void> _startAgain(Painting painting) async {
    final words = Words.of(context);
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        backgroundColor: Hue.paper,
        title: Text(
          words.startAgainAsk,
          style: Theme.of(context).textTheme.titleLarge,
        ),
        actionsOverflowButtonSpacing: 12,
        actions: [
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            style: FilledButton.styleFrom(
              backgroundColor: Hue.sky,
              foregroundColor: Hue.line,
            ),
            child: Text(words.startAgainYes),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, false),
            child: Text(words.startAgainNo),
          ),
        ],
      ),
    );
    if (sure == true) await painting.add(const ClearStep());
  }
}

/// The finished picture, large, and where it can go from here.
class _WellDone extends StatefulWidget {
  const _WellDone({
    required this.painting,
    required this.part,
    required this.name,
    required this.onName,
    required this.savePhoto,
    required this.trouble,
    required this.onGoOn,
    required this.onMore,
  });

  final Painting painting;
  final Part part;
  final String name;

  /// Only a free drawing gets its name from the child.
  final VoidCallback? onName;
  final SavePhoto savePhoto;

  /// The phone had no room for it.
  final bool trouble;
  final VoidCallback onGoOn, onMore;

  @override
  State<_WellDone> createState() => _WellDoneState();
}

class _WellDoneState extends State<_WellDone> {
  bool _busy = false;
  bool? _worked;

  Future<void> _photo() async {
    // Only a grown-up decides what goes out of the app.
    if (!await askGrownup(context) || !mounted) return;
    setState(() => _busy = true);
    try {
      await widget.savePhoto(
        await widget.painting.toPng(),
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
    final painting = widget.painting;
    final picture = Semantics(
      image: true,
      label: widget.name,
      child: Center(
        child: AspectRatio(
          aspectRatio: painting.width / painting.height,
          child: CustomPaint(painter: _Whole(painting)),
        ),
      ),
    );
    final rest = Column(
      mainAxisSize: MainAxisSize.min,
      spacing: 12,
      children: [
        Semantics(
          header: true,
          child: Text(
            words.wellDone,
            textAlign: TextAlign.center,
            style: text.headlineMedium,
          ),
        ),
        if (widget.trouble)
          Text(
            words.saveTrouble,
            textAlign: TextAlign.center,
            style: text.bodyLarge?.copyWith(color: Hue.danger),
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
        FilledButton.icon(
          onPressed: widget.onMore,
          style: FilledButton.styleFrom(
            backgroundColor: widget.part.crayon,
            foregroundColor: widget.part.onCrayon,
          ),
          icon: const Icon(Icons.grid_view_rounded),
          label: Text(
            widget.part == Part.mine ? words.myPictures : words.morePages,
          ),
        ),
        if (widget.onName case final onName?)
          FilledButton.icon(
            onPressed: onName,
            style: FilledButton.styleFrom(
              backgroundColor: Hue.paper,
              foregroundColor: Hue.line,
            ),
            icon: const Icon(Icons.label_rounded),
            label: Text(words.giveName),
          ),
        FilledButton.icon(
          onPressed: widget.onGoOn,
          style: FilledButton.styleFrom(
            backgroundColor: Hue.paper,
            foregroundColor: Hue.line,
          ),
          icon: const Icon(Icons.brush_rounded),
          label: Text(
            widget.part == Part.mine ? words.goOnDrawing : words.goOnColouring,
          ),
        ),
        if (_worked != true)
          FilledButton.icon(
            onPressed: _busy ? null : _photo,
            style: FilledButton.styleFrom(
              backgroundColor: Hue.paper,
              foregroundColor: Hue.line,
            ),
            icon: const Icon(Icons.lock_rounded),
            label: Text(words.savePicture),
          ),
      ],
    );
    return LayoutBuilder(
      builder: (context, space) => space.maxWidth > space.maxHeight
          ? Padding(
              padding: const EdgeInsets.all(16),
              child: Row(
                spacing: 24,
                children: [
                  Expanded(child: picture),
                  Expanded(
                    child: Center(child: SingleChildScrollView(child: rest)),
                  ),
                ],
              ),
            )
          : SingleChildScrollView(
              padding: const EdgeInsets.all(24),
              child: Column(
                spacing: 16,
                children: [
                  SizedBox(
                    height: min(space.maxHeight * .55, 640),
                    child: picture,
                  ),
                  rest,
                ],
              ),
            ),
    );
  }
}

class _Whole extends CustomPainter {
  _Whole(this.painting) : super(repaint: painting);

  final Painting painting;

  @override
  void paint(Canvas canvas, Size size) {
    canvas.scale(size.width / painting.width);
    painting.paintWhole(canvas);
  }

  @override
  bool shouldRepaint(_Whole old) => old.painting != painting;
}
