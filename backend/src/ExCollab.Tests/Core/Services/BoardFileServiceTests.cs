namespace ExCollab.Tests.Core.Services;

public sealed class BoardFileServiceTests
{
    private static readonly string allowedMimeTypes = new FilesOptions().AllowedMimeTypes;

    [Theory]
    [InlineData("image/png", "image/png")]
    [InlineData("IMAGE/PNG", "image/png")]
    [InlineData("image/svg+xml; charset=utf-8", "image/svg+xml")]
    [InlineData(" image/webp ", "image/webp")]
    public void AllowedMimeTypeIsReturnedAsConfigured(string contentType, string expected)
    {
        Assert.Equal(expected, BoardFileService.EnsureMimeType(contentType, allowedMimeTypes));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("text/html")]
    [InlineData("image/png-evil")]
    [InlineData("application/octet-stream")]
    public void OtherMimeTypesAreUnsupported(string? contentType)
    {
        var exception = Assert.Throws<ProblemException>(
            () => BoardFileService.EnsureMimeType(contentType, allowedMimeTypes));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, exception.Data[ExceptionDataKey.PROBLEM_CODE]);
    }

    [Fact]
    public void ConfiguredListMayHaveSpaces()
    {
        Assert.Equal("image/gif", BoardFileService.EnsureMimeType("image/gif", "image/png, image/gif"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("café")]
    public void FileIdMustBePrintableAscii(string fileId)
    {
        var exception = Assert.Throws<ProblemException>(() => BoardFileService.EnsureFileId(fileId));

        Assert.Equal(HttpStatusCode.BadRequest, exception.Data[ExceptionDataKey.PROBLEM_CODE]);
    }

    [Fact]
    public void FileIdIsLimitedTo128Characters()
    {
        BoardFileService.EnsureFileId(new string('f', 128));

        Assert.Throws<ProblemException>(() => BoardFileService.EnsureFileId(new string('f', 129)));
    }
}
