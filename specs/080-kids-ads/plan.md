# Plan 080

| Part | Files |
| --- | --- |
| The two places, the time between, no gap | `mobile/lib/ads/ads.dart` |
| Google's ads with the rules for children | `mobile/lib/ads/google_ads.dart` |
| Numbers of the app and permissions taken out | `mobile/android/app/build.gradle.kts`, `AndroidManifest.xml` |
| Settings and `/app-ads.txt` | `KidsSettings.cs`, `KidsSettingsPage.razor`, `KidsApi.cs`, `SiteAddress.cs` |

## Choices

- **New package `google_mobile_ads`** (Apache 2.0, by Google): AdMob can't be used without it, and Google allows only ad programs it has approved for families in an app for children.
- **The numbers of AdMob come with the build**, not from the server: a changed setting can never turn another account's ads on. They are public, no secrets.
- **The publisher number is checked** (pub- and 16 digits), so nobody can write a second line into `/app-ads.txt`.

## Going back

The switch in Studio: phones follow within an hour. No database change.
