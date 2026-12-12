namespace ExCollab.Tests.Core.Services;

public sealed class SnapshotServiceTests
{
    [Fact]
    public void RestoredNameIsMarkedOnce()
    {
        Assert.Equal("Roadmap (restored)", SnapshotService.GetRestoredName("Roadmap"));

        Assert.Equal("Roadmap (restored)", SnapshotService.GetRestoredName("Roadmap (restored)"));
    }

    [Fact]
    public void RestoredNameStaysWithinTheLimit()
    {
        var name = SnapshotService.GetRestoredName(new string('n', BoardService.MAX_NAME_LENGTH));

        Assert.Equal(BoardService.MAX_NAME_LENGTH, name.Length);

        Assert.EndsWith("n (restored)", name);
    }

    [Fact]
    public void RestoredNameDoesNotCutAnEmojiInHalf()
    {
        // the emoji's first half is the last character that would fit
        var start = new string('n', BoardService.MAX_NAME_LENGTH - " (restored)".Length - 1);

        Assert.Equal($"{start} (restored)", SnapshotService.GetRestoredName($"{start}🚀 and more"));
    }
}
