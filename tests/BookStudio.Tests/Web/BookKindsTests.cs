using BookStudio.Core.Books;
using BookStudio.Web.Components.Shared;

namespace BookStudio.Tests.Web;

public class BookKindsTests
{
    [Fact]
    public void Every_kind_of_book_has_one_tile() =>
        Assert.Equal(Enum.GetNames<BookType>().Append(BookKinds.Learning).Order(), BookKinds.All.Select(k => k.Value).Order());

    [Theory]
    [InlineData(nameof(BookType.ColourByExample), "Colouring with example")]
    [InlineData(BookKinds.Learning, "Learning book")]
    [InlineData("Something else", "Something else")]
    public void A_kind_is_named_as_on_its_tile(string kind, string name) => Assert.Equal(name, BookKinds.Name(kind));
}
