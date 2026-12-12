namespace ExCollab.Tests.Core.Services;

public sealed class ElementMergeTests
{
    [Fact]
    public void AnyElementReplacesAMissingOne()
    {
        Assert.True(ElementMerge.Replaces(Element("a", 1, 1), null));
    }

    [Theory]
    [InlineData(2, 9, 1, 5, true)]
    [InlineData(1, 1, 2, 5, false)]
    [InlineData(3, 4, 3, 9, true)]
    [InlineData(3, 9, 3, 4, false)]
    [InlineData(3, 4, 3, 4, false)]
    public void HigherVersionThenLowerNonceWins(
        int incomingVersion,
        long incomingNonce,
        int currentVersion,
        long currentNonce,
        bool expected)
    {
        var incoming = Element("a", incomingVersion, incomingNonce);

        var current = Element("a", currentVersion, currentNonce);

        Assert.Equal(expected, ElementMerge.Replaces(incoming, current));
    }
}
