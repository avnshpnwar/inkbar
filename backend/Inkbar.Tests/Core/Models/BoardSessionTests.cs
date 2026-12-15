namespace Inkbar.Tests.Core.Models;

public sealed class BoardSessionTests
{
    private readonly FakeTimeProvider timeProvider = new(T0);

    [Fact]
    public void NewElementIsUnsavedAndBroadcastInTheNextFrame()
    {
        var session = NewSession();

        var result = session.ApplyElements([Element("a", 1, 1)]);

        Assert.Equal(new ApplyResult(1, 0, null, 1), result);

        Assert.Equal(T0, session.OldestUnsavedAt);

        var frame = session.TakeFrame();

        Assert.Equal(1, frame!.Seq);

        Assert.Equal("a", Assert.Single(frame.Elements).ElementId);
    }

    [Theory]
    [InlineData(1, 5, 2, 9, 2, 9, 1)]
    [InlineData(2, 5, 1, 1, 2, 5, 0)]
    [InlineData(3, 9, 3, 4, 3, 4, 1)]
    [InlineData(3, 4, 3, 9, 3, 4, 0)]
    [InlineData(3, 4, 3, 4, 3, 4, 0)]
    public void SecondUpdateFollowsTheMergeRule(
        int firstVersion,
        long firstNonce,
        int secondVersion,
        long secondNonce,
        int expectedVersion,
        long expectedNonce,
        int expectedChanged)
    {
        var session = NewSession();

        session.ApplyElements([Element("a", firstVersion, firstNonce)]);

        var result = session.ApplyElements([Element("a", secondVersion, secondNonce)]);

        Assert.Equal(expectedChanged, result.ChangedCount);

        var stored = Assert.Single(session.GetScene().Elements);

        Assert.Equal(expectedVersion, stored.Version);

        Assert.Equal(expectedNonce, stored.VersionNonce);
    }

    [Fact]
    public void IdenticalUpdateIsNeitherUnsavedNorBroadcast()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 2, 7)]);

        session.TakeFrame();

        session.MarkSaved(session.TakeUnsaved()!);

        var result = session.ApplyElements([Element("a", 2, 7)]);

        Assert.Equal(0, result.ChangedCount);

        Assert.Null(session.TakeFrame());

        Assert.Null(session.TakeUnsaved());
    }

    [Fact]
    public void TombstoneDeletesAndAHigherVersionRestores()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        session.ApplyElements([Element("a", 2, 1, isDeleted: true)]);

        Assert.True(Assert.Single(session.GetScene().Elements).IsDeleted);

        session.ApplyElements([Element("a", 3, 1)]);

        Assert.False(Assert.Single(session.GetScene().Elements).IsDeleted);
    }

    [Fact]
    public void SameIdTwiceInOnePushResolvesTheSameInEitherOrder()
    {
        var older = Element("a", 4, 50, """{"label":"older"}""");

        var newer = Element("a", 4, 10, """{"label":"newer"}""");

        var forward = NewSession();

        forward.ApplyElements([older, newer]);

        var backward = NewSession();

        backward.ApplyElements([newer, older]);

        Assert.Equal(Describe(forward), Describe(backward));

        Assert.Equal(["a:4:10:{\"label\":\"newer\"}"], Describe(forward));
    }

    [Fact]
    public void UpdatesConvergeInEveryOrderWithDuplicates()
    {
        ElementEntry[] updates =
        [
            Element("a", 1, 5, """{"v":"a1"}"""),
            Element("a", 2, 7, """{"v":"a2-7"}"""),
            Element("a", 2, 3, """{"v":"a2-3"}"""),
            Element("b", 1, 1, """{"v":"b1"}"""),
            Element("b", 1, 1, """{"v":"b1"}"""),
            Element("a", 2, 3, """{"v":"a2-3"}""")
        ];

        var expected = Describe(ApplyOneByOne(updates));

        Assert.Equal(["a:2:3:{\"v\":\"a2-3\"}", "b:1:1:{\"v\":\"b1\"}"], expected);

        foreach (var permutation in Permutations(updates))
        {
            Assert.Equal(expected, Describe(ApplyOneByOne(permutation)));

            var batch = NewSession();

            batch.ApplyElements(permutation);

            Assert.Equal(expected, Describe(batch));
        }
    }

    [Fact]
    public void ElementLimitRejectsNewIdsButAcceptsUpdates()
    {
        var session = NewSession(new CollabOptions { MaxElementsPerBoard = 2 });

        var result = session.ApplyElements([Element("a", 1, 1), Element("b", 1, 1), Element("c", 1, 1)]);

        Assert.Equal(new ApplyResult(2, 1, ElementRejection.ElementLimitReached, 1), result);

        Assert.Equal(1, session.ApplyElements([Element("a", 2, 1, isDeleted: true)]).ChangedCount);

        Assert.Equal(2, session.ElementCount);
    }

    [Fact]
    public void BoardBytesLimitRejectsGrowthPastIt()
    {
        var session = NewSession(new CollabOptions { MaxBoardBytes = 30 });

        session.ApplyElements([Element("a", 1, 1, new string('x', 20))]);

        var rejected = session.ApplyElements([Element("b", 1, 1, new string('x', 20))]);

        Assert.Equal(ElementRejection.BoardBytesLimitReached, rejected.FirstRejection);

        // replacing a's 20 bytes with 25 keeps the board within 30
        var replaced = session.ApplyElements([Element("a", 2, 1, new string('x', 25))]);

        Assert.Equal(1, replaced.ChangedCount);
    }

    [Fact]
    public void StoredElementsAreNeitherUnsavedNorBroadcastButCount()
    {
        var session = NewSession(new CollabOptions { MaxElementsPerBoard = 1 }, Element("s", 3, 1, "0123456789"));

        Assert.Null(session.OldestUnsavedAt);

        Assert.Null(session.TakeUnsaved());

        Assert.Null(session.TakeFrame());

        Assert.True(session.ResidentBytes > 10);

        var result = session.ApplyElements([Element("a", 1, 1)]);

        Assert.Equal(ElementRejection.ElementLimitReached, result.FirstRejection);
    }

    [Fact]
    public void FramesCarryOnlyChangesAndHaveConsecutiveSeqs()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        Assert.Equal(1, session.TakeFrame()!.Seq);

        Assert.Null(session.TakeFrame());

        session.ApplyElements([Element("b", 1, 1)]);

        session.ApplyElements([Element("b", 2, 1)]);

        var frame = session.TakeFrame()!;

        Assert.Equal(2, frame.Seq);

        var element = Assert.Single(frame.Elements);

        Assert.Equal(("b", 2), (element.ElementId, element.Version));
    }

    [Fact]
    public void DeltaHoldsExactlyTheElementsChangedAfterLastSeq()
    {
        var session = NewSession(Element("stored", 1, 1));

        session.ApplyElements([Element("a", 1, 1)]);

        session.TakeFrame();

        session.ApplyElements([Element("b", 1, 1)]);

        session.TakeFrame();

        session.ApplyElements([Element("a", 2, 1, isDeleted: true)]);

        session.TakeFrame();

        Assert.Equal(["a:2", "b:1"], Delta(session, 1));

        Assert.Equal(["a:2", "b:1"], Delta(session, 0));

        Assert.Empty(Delta(session, 3));

        // a change not broadcast yet is included as well
        session.ApplyElements([Element("c", 1, 1)]);

        Assert.Equal(["c:1"], Delta(session, 3));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, -1)]
    [InlineData(true, 2)]
    public void UnknownEpochOrSeqRequiresAFullLoad(bool sameEpoch, long lastSeq)
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        session.TakeFrame();

        var epoch = sameEpoch ? session.Epoch : Guid.CreateVersion7();

        var outcome = session.GetChangesSince(epoch, lastSeq);

        var full = Assert.IsType<FullLoadRequired>(outcome.Value);

        Assert.Equal((session.Epoch, 1L), (full.Epoch, full.Seq));
    }

    [Fact]
    public void EveryLoadGetsANewEpoch()
    {
        Assert.NotEqual(NewSession().Epoch, NewSession().Epoch);
    }

    [Fact]
    public void EditDuringASaveStaysUnsaved()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1), Element("b", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        var saveBatch = session.TakeUnsaved()!;

        Assert.Equal(2, saveBatch.Elements.Count);

        timeProvider.Advance(TimeSpan.FromSeconds(1));

        session.ApplyElements([Element("a", 2, 1)]);

        session.MarkSaved(saveBatch);

        var next = session.TakeUnsaved()!;

        var element = Assert.Single(next.Elements);

        Assert.Equal(("a", 2), (element.ElementId, element.Version));

        Assert.Equal(saveBatch.TakenAt, session.OldestUnsavedAt);
    }

    [Fact]
    public void FailedSaveKeepsEverythingUnsaved()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1), Element("b", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(10));

        session.TakeUnsaved();

        Assert.Equal(2, session.TakeUnsaved()!.Elements.Count);

        Assert.Equal(T0, session.OldestUnsavedAt);
    }

    [Fact]
    public void SuccessfulSaveClearsTheUnsavedState()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        session.MarkSaved(session.TakeUnsaved()!);

        Assert.Null(session.OldestUnsavedAt);

        Assert.Null(session.TakeUnsaved());
    }

    [Fact]
    public void SavedPositionStopsBeforeTheOldestUnsavedChange()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        session.TakeFrame();

        session.ApplyElements([Element("b", 1, 1)]);

        session.TakeFrame();

        var saveBatch = session.TakeUnsaved()!;

        // "b" changes during the save, and "a" does not
        session.ApplyElements([Element("b", 2, 1)]);

        session.TakeFrame();

        session.MarkSaved(saveBatch);

        Assert.Equal(2, session.TakeSavedSeq());

        session.MarkSaved(session.TakeUnsaved()!);

        Assert.Equal(3, session.TakeSavedSeq());

        Assert.Null(session.TakeSavedSeq());
    }

    [Fact]
    public void SaveBeforeTheFrameCountsOnlyWhatTheFrameCarriesUnchanged()
    {
        var session = NewSession();

        var pushed = session.ApplyElements([Element("a", 1, 1)]);

        session.MarkSaved(session.TakeUnsaved()!);

        Assert.Null(session.TakeSavedSeq());

        session.TakeFrame();

        Assert.Equal(pushed.Seq, session.TakeSavedSeq());

        // saved before its frame, but the same frame also carries a later edit
        session.ApplyElements([Element("b", 1, 1)]);

        session.MarkSaved(session.TakeUnsaved()!);

        session.ApplyElements([Element("c", 1, 1)]);

        session.TakeFrame();

        Assert.Null(session.TakeSavedSeq());
    }

    [Fact]
    public void ElementPushedAgainKeepsThePositionOfItsFirstPush()
    {
        var session = NewSession(Element("s", 1, 1));

        Assert.Equal(0, session.ApplyElements([Element("s", 1, 1)]).Seq);

        session.ApplyElements([Element("a", 1, 1)]);

        session.TakeFrame();

        session.ApplyElements([Element("b", 1, 1)]);

        session.TakeFrame();

        Assert.Equal(1, session.ApplyElements([Element("a", 1, 1)]).Seq);
    }

    [Fact]
    public void OldestUnsavedChangeAndLastActivityTrackTheirOwnTimes()
    {
        var session = NewSession();

        session.ApplyElements([Element("a", 1, 1)]);

        timeProvider.Advance(TimeSpan.FromSeconds(5));

        session.ApplyElements([Element("b", 1, 1)]);

        Assert.Equal(T0, session.OldestUnsavedAt);

        Assert.Equal(T0.AddSeconds(5), session.LastActivityAt);

        // a stale update is not activity
        timeProvider.Advance(TimeSpan.FromSeconds(5));

        session.ApplyElements([Element("a", 1, 9)]);

        Assert.Equal(T0.AddSeconds(5), session.LastActivityAt);
    }

    private BoardSession NewSession(params ElementEntry[] storedElements)
    {
        return NewSession(new CollabOptions(), storedElements);
    }

    private BoardSession NewSession(CollabOptions collabOptions, params ElementEntry[] storedElements)
    {
        return new BoardSession(Guid.CreateVersion7(), storedElements, T0, collabOptions, timeProvider);
    }

    private BoardSession ApplyOneByOne(ElementEntry[] updates)
    {
        var session = NewSession();

        foreach (var update in updates)
        {
            session.ApplyElements([update]);
        }

        return session;
    }

    private static string[] Describe(BoardSession session)
    {
        return [.. session
            .GetScene()
            .Elements
            .Select(e => $"{e.ElementId}:{e.Version}:{e.VersionNonce}:{Encoding.UTF8.GetString(e.Data)}")
            .Order(StringComparer.Ordinal)];
    }

    private static string[] Delta(BoardSession session, long lastSeq)
    {
        var delta = Assert.IsType<ElementDelta>(session.GetChangesSince(session.Epoch, lastSeq).Value);

        return [.. delta.Elements
            .Select(e => $"{e.ElementId}:{e.Version}")
            .Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<ElementEntry[]> Permutations(ElementEntry[] items)
    {
        if (items.Length <= 1)
        {
            yield return items;
            yield break;
        }

        for (var i = 0; i < items.Length; i++)
        {
            ElementEntry[] rest = [.. items[..i], .. items[(i + 1)..]];

            foreach (var permutation in Permutations(rest))
            {
                yield return [items[i], .. permutation];
            }
        }
    }
}
