namespace BookStudio.Core.Activities;

/// <summary>The kinds of activity page an activity book can have (Phase 21). Seven are made by the app alone, for
/// free; five are built on one AI line drawing (see <see cref="ActivityRules.NeedsPicture"/>).</summary>
public enum ActivityKind
{
    Maze,
    DotToDot,
    SpotTheDifference,
    WordSearch,
    MatchPairs,
    CountAndWrite,
    Trace,
    WhatComesNext,
    HiddenThings,
    ColourByNumber,
    PictureSudoku,
    OtherHalf,

    // Only in made books (see MadeBook), never in a mixed or one-activity book. Learning books (Phase 55):
    TraceLetter,
    TraceNumber,
    TraceWords,
    MatchLetters,

    // Puzzle books (Phase 56):
    NumberSudoku,

    // Journals (Phase 57):
    JournalPage,
}
