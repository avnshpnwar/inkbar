namespace ExCollab.Tests.Core.Services;

public sealed class BoardServiceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void BoardNameIsRequired(string? name)
    {
        var exception = Assert.Throws<ProblemException>(() => BoardService.EnsureBoardName(name));

        AssertValidationError(exception, "name");
    }

    [Fact]
    public void BoardNameIsTrimmedAndLimitedTo100Characters()
    {
        Assert.Equal("Sprint planning", BoardService.EnsureBoardName("  Sprint planning \t"));

        Assert.Equal(new string('a', 100), BoardService.EnsureBoardName(new string('a', 100)));

        var exception = Assert.Throws<ProblemException>(() => BoardService.EnsureBoardName(new string('a', 101)));

        AssertValidationError(exception, "name");
    }

    [Theory]
    [InlineData("revenge sith", new[] { "revenge", "sith" })]
    [InlineData("  revenge \t  sith  ", new[] { "revenge", "sith" })]
    [InlineData("+revenge -sith", new[] { "revenge", "sith" })]
    [InlineData("\"revenge of\" (sith)*", new[] { "revenge", "of", "sith" })]
    [InlineData("real-time <board>~ @home", new[] { "real", "time", "board", "home" })]
    [InlineData("O'Brien café", new[] { "O'Brien", "café" })]
    public void SearchWordsDropOperatorsAndExtraWhitespace(string query, string[] expected)
    {
        Assert.Equal(expected, BoardService.EnsureSearchWords(query));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("+ - < > ( ) ~ * \" @")]
    public void SearchWithoutWordsIsRejected(string? query)
    {
        var exception = Assert.Throws<ProblemException>(() => BoardService.EnsureSearchWords(query));

        AssertValidationError(exception, "q");
    }

    [Fact]
    public void SearchQueryIsLimitedTo200Characters()
    {
        var longest = new string('a', 200);

        Assert.Equal([longest], BoardService.EnsureSearchWords($"  {longest}  "));

        var exception = Assert.Throws<ProblemException>(() => BoardService.EnsureSearchWords(new string('a', 201)));

        AssertValidationError(exception, "q");
    }

    [Fact]
    public void PagingDefaultsToFirstPageOf20()
    {
        Assert.Equal((1, 20), BoardService.EnsurePaging(null, null));

        Assert.Equal((1000, 50), BoardService.EnsurePaging(1000, 50));
    }

    [Theory]
    [InlineData(0, null, "page")]
    [InlineData(1001, null, "page")]
    [InlineData(null, 0, "pageSize")]
    [InlineData(null, 51, "pageSize")]
    public void PagingOutOfRangeIsRejected(int? page, int? pageSize, string key)
    {
        var exception = Assert.Throws<ProblemException>(() => BoardService.EnsurePaging(page, pageSize));

        AssertValidationError(exception, key);
    }

    private static void AssertValidationError(ProblemException exception, string key)
    {
        Assert.Equal(HttpStatusCode.BadRequest, exception.Data[ExceptionDataKey.PROBLEM_CODE]);

        var errors = Assert.IsType<Dictionary<string, List<string>>>(
            exception.Data[ExceptionDataKey.PROBLEM_BAD_REQUEST]);

        Assert.Equal([key], errors.Keys);
    }
}
