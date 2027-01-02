using BookStudio.Core.Books;

namespace BookStudio.Core.Money;

/// <summary>The spending limits, in rupees. Defaults come from configuration; the owner can change them in Settings.</summary>
public sealed record SpendLimits(
    decimal MonthlyInr = 9500m,
    decimal ColouringBookInr = 150m,
    decimal StoryBookInr = 300m,
    int MaxRedosPerPage = 3)
{
    public decimal BookLimitInr(BookType type) => type is BookType.Colouring or BookType.Activity or BookType.HowToDraw
        ? ColouringBookInr
        : StoryBookInr;

    /// <summary>The redraws allowed per page: the Settings value, never more than <see cref="Page.MaxRedos"/>.</summary>
    public int RedosPerPage => Math.Clamp(MaxRedosPerPage, 0, Page.MaxRedos);
}

public enum SpendVerdict
{
    Allowed,

    /// <summary>The month's AI limit would be passed: paid generation stops and the owner is alerted.</summary>
    MonthlyLimitReached,

    /// <summary>This book would pass its own limit: it waits for the owner's OK.</summary>
    BookLimitReached,

    /// <summary>The owner deleted the book: nothing more is spent on it.</summary>
    BookArchived,
}

/// <summary>The spending guard, checked before every paid AI call.</summary>
public static class SpendRules
{
    /// <summary>Share of the monthly limit at which the owner gets a warning.</summary>
    public const decimal WarnAtShare = 0.8m;

    /// <summary>True when spending goes from below to at or above the warning share of the monthly limit.</summary>
    public static bool CrossesWarning(SpendLimits limits, decimal beforeInr, decimal afterInr) =>
        limits.MonthlyInr > 0 && beforeInr < limits.MonthlyInr * WarnAtShare && afterInr >= limits.MonthlyInr * WarnAtShare;

    /// <param name="limits">The current limits.</param>
    /// <param name="spentThisMonthInr">All AI spending so far this calendar month (UTC).</param>
    /// <param name="spentOnBookInr">AI spending on this book so far, or 0 for calls not tied to a book.</param>
    /// <param name="bookType">The book's type, or null for calls not tied to a book (such as idea suggestions).</param>
    /// <param name="overBudgetApproved">The owner already OK'd this book going over its limit.</param>
    /// <param name="estimateInr">The most this call could cost.</param>
    public static SpendVerdict Check(
        SpendLimits limits,
        decimal spentThisMonthInr,
        decimal spentOnBookInr,
        BookType? bookType,
        bool overBudgetApproved,
        decimal estimateInr)
    {
        if (spentThisMonthInr + estimateInr > limits.MonthlyInr)
        {
            return SpendVerdict.MonthlyLimitReached;
        }

        if (bookType is { } type && !overBudgetApproved && spentOnBookInr + estimateInr > limits.BookLimitInr(type))
        {
            return SpendVerdict.BookLimitReached;
        }

        return SpendVerdict.Allowed;
    }

    /// <summary>The first moment of the calendar month (UTC) that <paramref name="now"/> falls in.</summary>
    public static DateTimeOffset MonthStart(DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
    }
}

/// <summary>Thrown when a spending guard stops a paid call. Nothing was spent.</summary>
public sealed class SpendLimitException(SpendVerdict verdict, string message) : Exception(message)
{
    public SpendVerdict Verdict { get; } = verdict;
}
