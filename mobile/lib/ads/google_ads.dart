import 'dart:async';

import 'package:google_mobile_ads/google_mobile_ads.dart';
import 'package:material_ui/material_ui.dart';

import 'ads.dart';

/// Google's own number for trying out: it only ever shows a test ad and earns nothing.
const _test = 'ca-app-pub-3940256099942544/9214589741';

/// The owner's numbers come with the build for the store (docs/kids-app/RUNNING.md). They are public, no secrets.
const _units = {
  AdSpot.stories: String.fromEnvironment('AD_STORIES', defaultValue: _test),
  AdSpot.colouring: String.fromEnvironment('AD_COLOURING', defaultValue: _test),
};

/// Every ad of this app is for children: child treatment, rated G, and not chosen by what somebody did before.
final childrensAds = RequestConfiguration(
  ageRestrictedTreatment: AgeRestrictedTreatment.child,
  maxAdContentRating: MaxAdContentRating.g,
);
const childrensRequest = AdRequest(nonPersonalizedAds: true);

/// Google's ads. Nothing of Google's starts before the first place that may show one.
class GoogleAds implements AdSource {
  Future<void>? _begun;

  /// The rules for children come first, so that no request is ever without them.
  Future<void> _begin() async {
    await MobileAds.instance.updateRequestConfiguration(childrensAds);
    await MobileAds.instance.initialize();
  }

  @override
  Future<ReadyAd?> load(AdSpot spot) async {
    await (_begun ??= _begin());
    final came = Completer<bool>();
    final banner = BannerAd(
      adUnitId: _units[spot]!,
      size: AdSize.banner,
      request: childrensRequest,
      listener: BannerAdListener(
        onAdLoaded: (_) => came.isCompleted ? null : came.complete(true),
        onAdFailedToLoad: (_, _) =>
            came.isCompleted ? null : came.complete(false),
      ),
    );
    await banner.load();
    final well = await came.future.timeout(
      const Duration(seconds: 15),
      onTimeout: () => false,
    );
    if (!well) {
      await banner.dispose();
      return null;
    }
    return ReadyAd(
      AdWidget(ad: banner),
      Size(AdSize.banner.width.toDouble(), AdSize.banner.height.toDouble()),
      banner.dispose,
    );
  }
}
