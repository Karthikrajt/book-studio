# Plan 077

| Part | Files |
| --- | --- |
| Kinds and checks | `Core/Kids/Games.cs` |
| Drafts, approval, what can be played | `Infrastructure/Kids/GameService.cs`, migration `KidsGames` (tables `Games`, `GameResults`) |
| Forms | `Components/Pages/Kids/KidsGames.razor`, `KidsGamePage.razor` |
| API | `Web/Kids/GameApi.cs`: `/activities`, `/activities/{id}`; stars in `/sync` |
| Rules on the phone | `mobile/lib/play/rules.dart`: five rule sets, plain Dart |
| Views | `put_view`, `memory_view`, `choose_view`, `find_view`, `maze_view`, in the frame of `game_screen.dart` |
| Stars on the phone | `my_games.dart`, table `game_results` (schema 4) |

## Choices

- **Five rule sets make all 14 kinds**: put (jigsaw, both kinds of matching, sorting), memory, choose (quiz, counting, numbers, letters, shapes, colours), find and maze. A challenge plays others one after the other.
- **A game points at a book and a page, never at a picture file.** The server looks the page up in the copy that is in the app at that moment.
- **Made-up questions are made on the phone**, in the app's language, so there is nothing to translate or to send.
- **Three little sounds** in `assets/sounds` are made by us with code.

## Going back

Two new tables that nothing else uses.
