using BookStudio.Core.Books;

namespace BookStudio.Web.Components.Shared;

/// <summary>What is happening to one page's picture.</summary>
public enum PictureState
{
    /// <summary>The drawing is there and nothing is changing it.</summary>
    Ready,

    /// <summary>Being drawn for the first time (the book is being made and this page has no drawing yet).</summary>
    Drawing,

    /// <summary>Not drawn yet, and nothing is drawing it right now.</summary>
    Queued,

    /// <summary>A new drawing is being made; the old one shows until it's ready.</summary>
    Redrawing,

    /// <summary>On the redraw list, after the page being redrawn now (pages are drawn one at a time, in order).</summary>
    RedrawQueued,
}

public static class PictureStates
{
    /// <summary>The state of a page's picture from the book's status and the page's own marks. Pages are drawn one at
    /// a time in page order, so only the first page still to draw shows as "drawing"; the rest wait.</summary>
    public static PictureState Of(Book book, Page page)
    {
        var working = book.Status is BookStatus.IdeaApproved or BookStatus.Generating or BookStatus.ChecksFailed
            && !BookJourney.IsStopped(book.StatusNote);
        var pages = book.CurrentVersion?.Pages ?? [];
        if (page.ImageAssetId is null)
        {
            var next = pages.Where(p => p.ImageAssetId is null).Select(p => p.Number).DefaultIfEmpty(page.Number).Min();
            return working && next == page.Number ? PictureState.Drawing : PictureState.Queued;
        }

        if (working && page.RedoRequested)
        {
            var next = pages.Where(p => p.RedoRequested && p.ImageAssetId is not null).Select(p => p.Number).DefaultIfEmpty(page.Number).Min();
            return next == page.Number ? PictureState.Redrawing : PictureState.RedrawQueued;
        }

        return PictureState.Ready;
    }
}
