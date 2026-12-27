# Plan: friends

- `Core/Books/Friends.cs`: starting names and looks, where they fit, and the words kept in `Book.FriendsLook` (new column).
- `FriendsCast`: reads the owner's characters for a new book. `BookDefaults.HeroesFor` adds the words after the heroes, so every planner and
  writer gets them without a new prompt.
- `CharacterReferences`: sends the friends' locked pictures, up to six with one drawing, everyone in the picture once first.
- `CharacterStudio.UseOwnPictureAsync`: puts an own picture on a white square, marked as an upload. No AI call.
- The six pictures in `Characters/Pictures` are cut from the owner's two pictures of the children.
