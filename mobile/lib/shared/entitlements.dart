import '../data/remote_settings.dart';

/// What can be unlocked one day. Everything in the first release is free and has ads in two lists.
enum Feature {
  noAds('no_ads');

  const Feature(this.key);

  final String key;
}

/// The one place that knows what this phone may use. Screens ask here and never look at a plan.
extension Entitlements on RemoteSettings {
  bool has(Feature feature) => features.contains(feature.key);

  bool showsAdsIn(String place) =>
      !has(Feature.noAds) && adPlaces.contains(place);
}
