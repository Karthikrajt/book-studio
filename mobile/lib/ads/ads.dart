import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import '../data/remote_settings.dart';
import '../l10n/words.dart';
import '../look/look.dart';
import '../shared/entitlements.dart';

/// The only two places that may ever show an ad. The server's words are the same (KidsSettings.AdPlaces).
enum AdSpot {
  stories('stories_list'),
  colouring('colouring_list');

  const AdSpot(this.key);

  final String key;
}

/// An ad that has arrived.
class ReadyAd {
  const ReadyAd(this.view, this.size, this.dispose);

  final Widget view;
  final Size size;
  final VoidCallback dispose;
}

/// Where ads come from. Tests have their own.
abstract interface class AdSource {
  /// Null: there is none, for whatever reason.
  Future<ReadyAd?> load(AdSpot spot);
}

/// Asks for ads, and not too often.
class Ads {
  Ads(this._source);

  final AdSource _source;
  DateTime? _shownAt;

  Future<ReadyAd?> ask(AdSpot spot, Duration apart) async {
    bool tooSoon() => switch (_shownAt) {
      final at? => DateTime.now().difference(at) < apart,
      null => false,
    };
    if (tooSoon()) return null;
    ReadyAd? ad;
    try {
      ad = await _source.load(spot);
    } on Object {
      return null; // Without an ad the page looks finished.
    }
    if (ad == null) return null;
    if (tooSoon()) {
      ad.dispose();
      return null;
    }
    _shownAt = DateTime.now();
    return ad;
  }
}

/// One small ad at the end of a list, on its own ground and marked as one. Until it is there, and when there is none, nothing:
/// no gap and no wait.
class AdPlace extends StatefulWidget {
  const AdPlace(this.spot, {super.key});

  final AdSpot spot;

  /// At least this far from anything a child touches.
  static const apart = 32.0;

  @override
  State<AdPlace> createState() => _AdPlaceState();
}

class _AdPlaceState extends State<AdPlace> {
  ReadyAd? _ad;
  bool _asked = false;

  Future<void> _ask(RemoteSettings settings) async {
    if (_asked) return;
    _asked = true;
    final ad = await context.read<Ads>().ask(widget.spot, settings.adsApart);
    if (!mounted) return ad?.dispose();
    setState(() => _ad = ad);
  }

  void _drop() {
    _ad?.dispose();
    _ad = null;
    _asked = false;
  }

  @override
  void dispose() {
    _ad?.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final settings = context.watch<SettingsCubit>().state;
    if (!settings.showsAdsIn(widget.spot.key)) {
      _drop();
      return const SizedBox.shrink();
    }
    unawaited(_ask(settings));
    final ad = _ad;
    if (ad == null) return const SizedBox.shrink();
    return LayoutBuilder(
      builder: (context, space) => space.maxWidth < ad.size.width
          ? const SizedBox.shrink()
          : Padding(
              padding: const EdgeInsets.symmetric(vertical: AdPlace.apart),
              child: ColoredBox(
                color: Hue.paper,
                child: Column(
                  children: [
                    Padding(
                      padding: const EdgeInsets.symmetric(vertical: 4),
                      child: Text(
                        Words.of(context).ad,
                        style: Theme.of(context).textTheme.bodyMedium,
                      ),
                    ),
                    SizedBox.fromSize(size: ad.size, child: ad.view),
                    const SizedBox(height: 8),
                  ],
                ),
              ),
            ),
    );
  }
}
