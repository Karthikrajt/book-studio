# Answers for the Play Store (draft, for the owner and a lawyer)

Checked against the code on 2 January 2027. Look again if the app changes.

## Who the app is for

**Children and adults** ("mixed"), ages 5 and under, 6 to 8, 9 to 12, and 18 and over. Reason: the app offers Gmail sign-in to grown-ups behind a question for the year of birth, and Google doesn't allow such a sign-in in an app that is only for children ([Families policy](https://support.google.com/googleplay/android-developer/answer/9893335?hl=en)). If Google sees it otherwise, set "Signing in with Google" to "Not offered" in Studio; the app then works the same without accounts.

## Data safety

| Kind of data | Collected | Shared | Needed or chosen | For |
| --- | --- | --- | --- | --- |
| Name, email address, user id | Only with an account | No | Chosen | The account |
| Other content made by users (drawings and their names) | Only with an account | No | Chosen | The app's function |
| App activity (books opened, how far, games) | With an account tied to it; without one only as sums | No | Chosen | The app's function, statistics |
| Rough place (from the internet address) | By Google's ads | With Google | Needed while ads are on | Ads, statistics, stopping fraud |
| App activity (ad seen or tapped) | By Google's ads | With Google | Needed while ads are on | The same |
| App info and performance (crashes, speed) | By Google's ads | With Google | Needed while ads are on | The same |
| Device or other ids (Google's number for this app on this phone; not the advertising number) | By Google's ads | With Google | Needed while ads are on | The same |

- Encrypted on the way: yes. Can people ask for deletion: yes, in the app and at `https://dhiruvs.in/kids/delete-account.html`.
- Privacy page: `https://dhiruvs.in/kids/privacy.html`.

## Other forms

| Question | Answer |
| --- | --- |
| Contains ads | Yes, from the day they are switched on. Say yes from the start |
| Uses the advertising number | No |
| Foreground service | Media playback: a story goes on with the screen off |
| Content rating | No violence, fear, bad words, gambling, chat or shared content; drawings are private |
| Made with AI | Books are made with the help of AI and a person checks each one; the app itself makes nothing with AI |
| News, health, money, government | No |
