# What the tool that makes the app smaller must leave alone.

# Google's ads bring Android's WorkManager, which keeps its list in a Room database. Room makes it by its name, so the
# constructor looks unused. Without it the app closes at once when it is opened.
-keep class * extends androidx.room.RoomDatabase { <init>(); }
