namespace BookStudio.Core.Activities;

/// <summary>The kinds of activity page an activity book can have (Phase 19). Seven are made by the app alone, for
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
}
