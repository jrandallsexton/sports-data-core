using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Moq;

using SportsData.Core.Common;
using SportsData.Core.Eventing;
using SportsData.Core.Eventing.Events.Contests;
using SportsData.Producer.Application.Contests;
using SportsData.Core.Processing;
using SportsData.Producer.Application.Contests.Jobs.ContestEnrichment;
using SportsData.Producer.Application.FranchiseContestFacts.Commands.ProjectContestFacts;
using SportsData.Producer.Enums;
using SportsData.Producer.Infrastructure.Data.Entities;
using SportsData.Producer.Infrastructure.Data.Football.Entities;

using Xunit;

namespace SportsData.Producer.Tests.Unit.Application.Contests.Jobs.ContestEnrichment;

public class FootballContestEnrichmentProcessorTests : ProducerTestBase<FootballContestEnrichmentProcessor>
{
    private readonly FootballContestEnrichmentProcessor _sut;

    private static readonly Guid AwayFranchiseSeasonId = Guid.NewGuid();
    private static readonly Guid HomeFranchiseSeasonId = Guid.NewGuid();

    public FootballContestEnrichmentProcessorTests()
    {
        Mocker.Use(typeof(IDateTimeProvider), new Mock<IDateTimeProvider>().Object);
        Mock.Get(Mocker.Get<IDateTimeProvider>())
            .Setup(x => x.UtcNow())
            .Returns(new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc));

        _sut = Mocker.CreateInstance<FootballContestEnrichmentProcessor>();
    }

    #region Process — guard clauses

    [Fact]
    public async Task Process_WhenCompetitionNotFound_ReturnsEarly()
    {
        var command = new EnrichContestCommand(Guid.NewGuid(), Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenContestAlreadyFinalized_SkipsWithoutPublishing()
    {
        // D4 short-circuit (docs/contest-finalization-event-restructure.md):
        // a Contest already carrying FinalizedUtc means the work is done.
        // Re-runs (admin replay, at-least-once redelivery, event+cron overlap)
        // must no-op rather than re-doing the work and re-publishing.
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var contestToFinalize = await FootballDataContext.Contests.FindAsync(contestId);
        contestToFinalize!.FinalizedUtc = new DateTime(2026, 3, 9, 23, 30, 0, DateTimeKind.Utc);
        contestToFinalize.AwayScore = 21;
        contestToFinalize.HomeScore = 28;
        await FootballDataContext.SaveChangesAsync();

        // Decoy scoring plays the enrichment processor would otherwise read
        // (CompetitionPlays is its primary write path). Different scores than
        // the seeded 21-28 so that if the D4 short-circuit were removed, the
        // processor would proceed past the guard, load the last scoring play
        // (7-14), and overwrite the contest — failing both assertions below.
        // Without these decoys the test passes for the wrong reason: the
        // "no plays or competitor scores → return early" guard at the bottom
        // of the processor catches the empty case instead of D4.
        FootballDataContext.CompetitionPlays.AddRange(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 7, homeScore: 0, period: 1, clock: 600),
            CreatePlay(competitionId, scoringPlay: true, awayScore: 7, homeScore: 14, period: 4, clock: 300));
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        // No publish — short-circuit fires before the publish site.
        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);

        // Scores untouched — verifies the short-circuit ran, not just that publish
        // was suppressed. If D4 were removed, the decoy scoring play would overwrite
        // these to 7-14.
        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(21);
        contest.HomeScore.Should().Be(28);
    }

    [Fact]
    public async Task Process_WhenNoCompetitors_ReturnsEarly()
    {
        var contestId = Guid.NewGuid();
        var contest = CreateContest(contestId);
        var competition = new FootballCompetition
        {
            Id = Guid.NewGuid(),
            ContestId = contestId,
            Contest = contest,
            Competitors = new List<CompetitionCompetitorBase>()
        };

        FootballDataContext.Contests.Add(contest);
        FootballDataContext.Competitions.Add(competition);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenOnlyHomeCompetitor_ReturnsEarly()
    {
        var contestId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var contest = CreateContest(contestId);
        var competition = new FootballCompetition
        {
            Id = competitionId,
            ContestId = contestId,
            Contest = contest,
            Competitors = new List<CompetitionCompetitorBase>
            {
                CreateCompetitor(competitionId, HomeFranchiseSeasonId, "home")
            }
        };

        FootballDataContext.Contests.Add(contest);
        FootballDataContext.Competitions.Add(competition);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenOnlyAwayCompetitor_ReturnsEarly()
    {
        var contestId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var contest = CreateContest(contestId);
        var competition = new FootballCompetition
        {
            Id = competitionId,
            ContestId = contestId,
            Contest = contest,
            Competitors = new List<CompetitionCompetitorBase>
            {
                CreateCompetitor(competitionId, AwayFranchiseSeasonId, "away")
            }
        };

        FootballDataContext.Contests.Add(contest);
        FootballDataContext.Competitions.Add(competition);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenStatusNotFinal_ReturnsEarly()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_SCHEDULED");

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenCompetitorIsNotOneOfTheContestTeams_DoesNotFinalize()
    {
        // 2026-11-28: a placeholder ("TBD") competitor row outlived ESPN's
        // swap to the real team, and enrichment finalized against it,
        // recording a wrong score and TBD as the winner. A final game whose
        // competitor rows are not the contest's teams must not be finalized.
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var placeholderFranchiseSeasonId = Guid.NewGuid();
        var away = await FootballDataContext.CompetitionCompetitors
            .FirstAsync(c => c.CompetitionId == competitionId && c.HomeAway == "away");
        away.FranchiseSeasonId = placeholderFranchiseSeasonId;

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 0, homeScore: 28, period: 4, clock: 300));
        await FootballDataContext.SaveChangesAsync();

        await _sut.Process(new EnrichContestCommand(contestId, Guid.NewGuid()));

        var contest = await FootballDataContext.Contests.AsNoTracking().FirstAsync(c => c.Id == contestId);
        contest.FinalizedUtc.Should().BeNull();
        contest.AwayScore.Should().BeNull();
        contest.HomeScore.Should().BeNull();
        contest.WinnerFranchiseSeasonId.Should().BeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenStatusNull_ReturnsEarly()
    {
        var contestId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var contest = CreateContest(contestId);
        var competition = new FootballCompetition
        {
            Id = competitionId,
            ContestId = contestId,
            Contest = contest,
            Status = null,
            Competitors = new List<CompetitionCompetitorBase>
            {
                CreateCompetitor(competitionId, AwayFranchiseSeasonId, "away"),
                CreateCompetitor(competitionId, HomeFranchiseSeasonId, "home")
            }
        };

        FootballDataContext.Contests.Add(contest);
        FootballDataContext.Competitions.Add(competition);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());

        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Process — scoring from plays

    [Fact]
    public async Task Process_WhenFinalWithScoringPlays_SetsScoresFromLastScoringPlay()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        // Seed scoring plays
        FootballDataContext.CompetitionPlays.AddRange(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 7, homeScore: 0, period: 1, clock: 600),
            CreatePlay(competitionId, scoringPlay: false, awayScore: 7, homeScore: 0, period: 2, clock: 800),
            CreatePlay(competitionId, scoringPlay: true, awayScore: 14, homeScore: 7, period: 3, clock: 500),
            CreatePlay(competitionId, scoringPlay: true, awayScore: 14, homeScore: 14, period: 4, clock: 300)
        );
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(14);
        contest.HomeScore.Should().Be(14);
        contest.FinalizedUtc.Should().NotBeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Process_WhenFinal_PublishesContestFinalized_CarryingBothParticipants()
    {
        // The Producer's ContestFinalizedHandler enqueues record
        // enrichment per participant from these two ids; each must be the
        // competitor on that side, never swapped.
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 10, homeScore: 21, period: 4, clock: 30));
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(
                It.Is<ContestFinalized>(e =>
                    e.AwayFranchiseSeasonId == AwayFranchiseSeasonId &&
                    e.HomeFranchiseSeasonId == HomeFranchiseSeasonId),
                It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// The touchdown and its extra point share a period AND a clock — the game
    /// clock does not run between them. Ordering by period DESC, clock ASC
    /// therefore ties, and whichever row the provider returns first wins; when
    /// that was the touchdown, the PAT was dropped and the score landed a point
    /// low. The audit processor derives its expected score from MAX competitor
    /// scores, saw the higher value, cleared FinalizedUtc and re-queued
    /// enrichment, which re-derived the same low score — an unbounded loop
    /// (prod 2026-09-18, 200+ contests/day; Jaguars at Colts cycled 4 times in
    /// 18 hours). Cumulative scores never decrease, so MAX is the final score.
    ///
    /// Run BOTH seed orders. Whatever rule the provider uses to break a tie on
    /// (PeriodNumber, ClockValue) — insertion order, key order, anything — one
    /// of the two cases necessarily puts the touchdown in the winning position,
    /// so an ordering-based read returns 12 and fails. That makes the test pin
    /// the fix without depending on tie behaviour nobody specifies. MAX has no
    /// tie to break and passes both.
    /// </summary>
    [Theory]
    [InlineData(true)]   // extra point seeded first
    [InlineData(false)]  // touchdown seeded first
    public async Task Process_WhenTouchdownAndExtraPointShareClock_TakesTheHigherCumulativeScore(
        bool seedExtraPointFirst)
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        // Same period AND same clock: the game clock does not run between a
        // touchdown and its extra point.
        var touchdown = CreatePlay(competitionId, scoringPlay: true, awayScore: 12, homeScore: 23, period: 4, clock: 70);
        var extraPoint = CreatePlay(competitionId, scoringPlay: true, awayScore: 13, homeScore: 23, period: 4, clock: 70);

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 6, homeScore: 23, period: 4, clock: 153));
        FootballDataContext.CompetitionPlays.AddRange(
            seedExtraPointFirst
                ? new[] { extraPoint, touchdown }
                : new[] { touchdown, extraPoint });
        await FootballDataContext.SaveChangesAsync();

        await _sut.Process(new EnrichContestCommand(contestId, Guid.NewGuid()));

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(13);
        contest.HomeScore.Should().Be(23);
        // Pins the ScoringPlay branch specifically (no competitor score rows
        // are seeded): without this, a run that returned early could leave
        // the right-looking scores from some other path.
        contest.FinalizedUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Process_WhenFinalWithScoringPlays_SetsWinner()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 21, homeScore: 28, period: 4, clock: 100));
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
    }

    #endregion

    #region Process — competitor scores first, scoring plays as fallback

    [Fact]
    public async Task Process_WhenNoPlaysButHasCompetitorScores_UsesScoreFallback()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        // Get the competitors to seed scores against
        var competition = await FootballDataContext.Competitions
            .Include(c => c.Competitors)
            .FirstAsync(c => c.Id == competitionId);

        var away = competition.Competitors.First(c => c.HomeAway == "away");
        var home = competition.Competitors.First(c => c.HomeAway == "home");

        FootballDataContext.CompetitionCompetitorScores.AddRange(
            new CompetitionCompetitorScore
            {
                Id = Guid.NewGuid(),
                CompetitionCompetitorId = away.Id,
                Value = 17,
                DisplayValue = "17",
                Winner = false,
                SourceId = "1",
                SourceDescription = "Final"
            },
            new CompetitionCompetitorScore
            {
                Id = Guid.NewGuid(),
                CompetitionCompetitorId = home.Id,
                Value = 24,
                DisplayValue = "24",
                Winner = true,
                SourceId = "1",
                SourceDescription = "Final"
            }
        );
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(17);
        contest.HomeScore.Should().Be(24);
        contest.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        contest.FinalizedUtc.Should().NotBeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Process_WhenNoPlaysAndOnlyOneTeamHasScore_ReturnsEarly()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var competition = await FootballDataContext.Competitions
            .Include(c => c.Competitors)
            .FirstAsync(c => c.Id == competitionId);

        var away = competition.Competitors.First(c => c.HomeAway == "away");

        // Only seed away score — home has none
        FootballDataContext.CompetitionCompetitorScores.Add(
            new CompetitionCompetitorScore
            {
                Id = Guid.NewGuid(),
                CompetitionCompetitorId = away.Id,
                Value = 17,
                DisplayValue = "17",
                Winner = false,
                SourceId = "1",
                SourceDescription = "Final"
            });
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc.Should().BeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenNoPlaysAndNoCompetitorScores_ReturnsEarly()
    {
        var (contestId, _) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc.Should().BeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Historical play-by-play is often partial. USC at Washington State 2010
    /// had scoring plays that topped out at 7-7 while ESPN's competitor score
    /// was 50-16; reading the plays first stored a tie with no winner. The
    /// competitor score wins whenever it exists.
    /// </summary>
    [Fact]
    public async Task Process_WhenCompetitorScoresAndPartialScoringPlays_UsesCompetitorScores()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        FootballDataContext.CompetitionPlays.AddRange(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 7, homeScore: 0, period: 1, clock: 600),
            CreatePlay(competitionId, scoringPlay: true, awayScore: 7, homeScore: 7, period: 2, clock: 300));
        await SeedCompetitorScores(competitionId, awayScore: 50, homeScore: 16);

        await _sut.Process(new EnrichContestCommand(contestId, Guid.NewGuid()));

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(50);
        contest.HomeScore.Should().Be(16);
        contest.WinnerFranchiseSeasonId.Should().Be(AwayFranchiseSeasonId);
        contest.FinalizedUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Process_WhenCompetitorScoresAreBootstrapZeroZero_UsesScoringPlays()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 21, homeScore: 28, period: 4, clock: 100));
        await SeedCompetitorScores(competitionId, awayScore: 0, homeScore: 0);

        await _sut.Process(new EnrichContestCommand(contestId, Guid.NewGuid()));

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.AwayScore.Should().Be(21);
        contest.HomeScore.Should().Be(28);
        contest.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        contest.FinalizedUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Process_WhenCompetitorScoresAreBootstrapZeroZeroAndNoScoringPlays_ReturnsEarly()
    {
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        await SeedCompetitorScores(competitionId, awayScore: 0, homeScore: 0);

        await _sut.Process(new EnrichContestCommand(contestId, Guid.NewGuid()));

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc.Should().BeNull();

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Process — odds-late path

    [Fact]
    public async Task Process_WhenPushAtPrimaryOddsSpread_DenormAndEventCarryNull_RowKeepsSentinel()
    {
        // 2026-09-07 SMU@FSU regression: the odds ROW's push sentinel
        // (Guid.Empty) must not leak onto the Contest denorm or the
        // ContestFinalized wire, whose documented contract is null on a true
        // spread push. Home favored by 3, loses by exactly 3 -> push.
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        FootballDataContext.CompetitionPlays.Add(
            CreatePlay(competitionId, scoringPlay: true, awayScore: 27, homeScore: 24, period: 4, clock: 10));

        FootballDataContext.CompetitionOdds.Add(new CompetitionOdds
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            ProviderRef = new Uri("https://example.com/odds/draftkings"),
            ProviderId = "100",
            ProviderName = "DraftKings",
            Spread = 3m, // home +3: 24 + 3 == 27 -> lands exactly on the line
            OverUnder = 52.5m
        });
        await FootballDataContext.SaveChangesAsync();

        ContestFinalized published = null!;
        Mock.Get(Mocker.Get<IEventBus>())
            .Setup(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()))
            .Callback<ContestFinalized, CancellationToken>((evt, _) => published = evt)
            .Returns(Task.CompletedTask);

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        // The row keeps its sentinel (null there means "no spread") ...
        var oddsAfter = await FootballDataContext.CompetitionOdds
            .FirstAsync(o => o.CompetitionId == competitionId);
        oddsAfter.AtsWinnerFranchiseSeasonId.Should().Be(Guid.Empty);

        // ... but the denorm and the wire honor the null-means-push contract.
        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.SpreadWinnerFranchiseSeasonId.Should().BeNull(
            "the sentinel must be translated at the denorm boundary");
        published.Should().NotBeNull();
        published.SpreadWinnerFranchiseSeasonId.Should().BeNull(
            "ContestFinalized documents null on a true spread push");
    }

    [Fact]
    public async Task Process_WhenContestFinalizedAndAllOddsFinalized_NoOp()
    {
        // Both Contest and every CompetitionOdds row carry FinalizedUtc.
        // Three-state branch returns "Nothing to do" without touching odds
        // (must not re-stamp already-final rows — that breaks the audit
        // trail of when the odds row originally finalized).
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc = new DateTime(2026, 3, 9, 23, 30, 0, DateTimeKind.Utc);
        contest.AwayScore = 21;
        contest.HomeScore = 28;
        contest.WinnerFranchiseSeasonId = HomeFranchiseSeasonId;

        var oddsFinalizedAt = new DateTime(2026, 3, 9, 23, 30, 0, DateTimeKind.Utc);
        var oddsRow = new CompetitionOdds
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            ProviderRef = new Uri("https://example.com/odds/draftkings"),
            ProviderId = "draftkings",
            ProviderName = "DraftKings",
            Spread = -7m,
            OverUnder = 45.5m,
            FinalizedUtc = oddsFinalizedAt,
            WinnerFranchiseSeasonId = HomeFranchiseSeasonId,
            AtsWinnerFranchiseSeasonId = HomeFranchiseSeasonId,
            OverUnderResult = OverUnderResult.Over
        };
        FootballDataContext.CompetitionOdds.Add(oddsRow);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        // FinalizedUtc unchanged — proves the early-return fired before
        // EnrichOddsResults could re-stamp the row.
        var oddsAfter = await FootballDataContext.CompetitionOdds.FindAsync(oddsRow.Id);
        oddsAfter!.FinalizedUtc.Should().Be(oddsFinalizedAt);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Process_WhenContestFinalizedAndOddsUnfinalized_FinalizesOddsOnly()
    {
        // Contest finalized earlier; a CompetitionOdds row arrived late with
        // FinalizedUtc null. Odds-late path finalizes only the unfinalized
        // row, reuses persisted Contest scores (no re-derivation), and does
        // NOT republish ContestFinalized (downstream picks scoring already
        // ran — republishing would double-score).
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var contestPriorFinalizedUtc = new DateTime(2026, 3, 9, 23, 30, 0, DateTimeKind.Utc);
        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc = contestPriorFinalizedUtc;
        contest.AwayScore = 14;
        contest.HomeScore = 28;
        contest.WinnerFranchiseSeasonId = HomeFranchiseSeasonId;

        var oddsRowLate = new CompetitionOdds
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            ProviderRef = new Uri("https://example.com/odds/draftkings"),
            ProviderId = "draftkings",
            ProviderName = "DraftKings",
            Spread = -7m,           // home favored — 28+(-7)=21 vs 14 → home covers
            OverUnder = 50m,        // total 42 < 50 → Under
            FinalizedUtc = null
        };

        // Regression guard: a SECOND odds row that's already finalized with
        // distinct pre-computed values. If EnrichOddsResults were called
        // against all odds (not just unfinalizedOdds), this row's
        // FinalizedUtc would be re-stamped and its OverUnderResult would
        // flip from Over → Under. The asserts below catch that.
        var alreadyFinalizedUtc = new DateTime(2026, 3, 9, 20, 0, 0, DateTimeKind.Utc);
        var oddsRowAlreadyFinalized = new CompetitionOdds
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            ProviderRef = new Uri("https://example.com/odds/fanduel"),
            ProviderId = "fanduel",
            ProviderName = "FanDuel",
            Spread = -7m,
            OverUnder = 40m,        // total 42 > 40 → Over (distinct from late row's Under)
            FinalizedUtc = alreadyFinalizedUtc,
            WinnerFranchiseSeasonId = HomeFranchiseSeasonId,
            AtsWinnerFranchiseSeasonId = HomeFranchiseSeasonId,
            OverUnderResult = OverUnderResult.Over
        };

        FootballDataContext.CompetitionOdds.Add(oddsRowLate);
        FootballDataContext.CompetitionOdds.Add(oddsRowAlreadyFinalized);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        // Late row: finalized with computed result fields.
        var lateAfter = await FootballDataContext.CompetitionOdds.FindAsync(oddsRowLate.Id);
        lateAfter!.FinalizedUtc.Should().NotBeNull();
        lateAfter.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        lateAfter.AtsWinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        lateAfter.OverUnderResult.Should().Be(OverUnderResult.Under);

        // Already-finalized row: every derived field unchanged. Verifies
        // EnrichOddsResults was called only against the unfinalized subset.
        var alreadyFinalizedAfter = await FootballDataContext.CompetitionOdds.FindAsync(oddsRowAlreadyFinalized.Id);
        alreadyFinalizedAfter!.FinalizedUtc.Should().Be(alreadyFinalizedUtc);
        alreadyFinalizedAfter.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        alreadyFinalizedAfter.AtsWinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        alreadyFinalizedAfter.OverUnderResult.Should().Be(OverUnderResult.Over);

        // Contest.FinalizedUtc untouched (no double-stamp).
        var contestAfter = await FootballDataContext.Contests.FindAsync(contestId);
        contestAfter!.FinalizedUtc.Should().Be(contestPriorFinalizedUtc);

        // No republish — downstream picks scoring already ran for this Contest.
        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);

        // ... so the team-game facts are re-projected directly instead.
        Mocker.GetMock<IProvideBackgroundJobs>().Verify(x => x.Enqueue<IProjectContestFactsCommandHandler>(
            It.IsAny<System.Linq.Expressions.Expression<Func<IProjectContestFactsCommandHandler, Task>>>()),
            Times.Once);
    }

    [Fact]
    public async Task Process_WhenContestFinalizedButScoresNull_WarnsAndReturns()
    {
        // Stale partial-failure shape: Contest.FinalizedUtc set but
        // AwayScore/HomeScore null. Odds-late path bails with a warning
        // rather than feed nulls into EnrichOddsResults.
        var (contestId, competitionId) = await SeedCompetitionWithStatus("STATUS_FINAL");

        var contest = await FootballDataContext.Contests.FindAsync(contestId);
        contest!.FinalizedUtc = new DateTime(2026, 3, 9, 23, 30, 0, DateTimeKind.Utc);
        // AwayScore and HomeScore stay null intentionally.
        await FootballDataContext.SaveChangesAsync();

        var oddsRow = new CompetitionOdds
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            ProviderRef = new Uri("https://example.com/odds"),
            ProviderId = "draftkings",
            ProviderName = "DraftKings",
            Spread = -7m,
            OverUnder = 45.5m,
            FinalizedUtc = null
        };
        FootballDataContext.CompetitionOdds.Add(oddsRow);
        await FootballDataContext.SaveChangesAsync();

        var command = new EnrichContestCommand(contestId, Guid.NewGuid());
        await _sut.Process(command);

        // Odds row stays unfinalized — bail fired before EnrichOddsResults.
        var oddsAfter = await FootballDataContext.CompetitionOdds.FindAsync(oddsRow.Id);
        oddsAfter!.FinalizedUtc.Should().BeNull();
        oddsAfter.WinnerFranchiseSeasonId.Should().BeNull();
        oddsAfter.AtsWinnerFranchiseSeasonId.Should().BeNull();
        oddsAfter.OverUnderResult.Should().Be(OverUnderResult.None);

        Mock.Get(Mocker.Get<IEventBus>())
            .Verify(x => x.Publish(It.IsAny<ContestFinalized>(), It.IsAny<CancellationToken>()), Times.Never);

        // Warning emitted exactly once and references the null-score
        // condition. Matches on a short, stable property-name fragment
        // ("AwayScore") rather than the full message text so harmless
        // wording tweaks don't break the test, while still confirming
        // the warning describes the right scenario.
        Mock.Get(Mocker.Get<ILogger<FootballContestEnrichmentProcessor>>())
            .Verify(
                x => x.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("AwayScore")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);
    }

    #endregion

    #region GetOverUnderResult

    [Fact]
    public void GetOverUnderResult_WhenTotalExceedsLine_ReturnsOver()
    {
        var result = _sut.GetOverUnderResult(awayScore: 28, homeScore: 31, overUnder: 45.5m);

        result.Should().Be(OverUnderResult.Over);
    }

    [Fact]
    public void GetOverUnderResult_WhenTotalBelowLine_ReturnsUnder()
    {
        var result = _sut.GetOverUnderResult(awayScore: 10, homeScore: 14, overUnder: 45.5m);

        result.Should().Be(OverUnderResult.Under);
    }

    [Fact]
    public void GetOverUnderResult_WhenTotalEqualsLine_ReturnsPush()
    {
        var result = _sut.GetOverUnderResult(awayScore: 21, homeScore: 24, overUnder: 45.0m);

        result.Should().Be(OverUnderResult.Push);
    }

    #endregion

    #region GetSpreadWinnerFranchiseSeasonId

    [Fact]
    public void GetSpreadWinner_WhenHomeCoversSpread_ReturnsHomeFranchise()
    {
        var result = _sut.GetSpreadWinnerFranchiseSeasonId(
            AwayFranchiseSeasonId, HomeFranchiseSeasonId,
            awayScore: 14, homeScore: 28, spread: -7m);

        result.Should().Be(HomeFranchiseSeasonId);
    }

    [Fact]
    public void GetSpreadWinner_WhenAwayCoversSpread_ReturnsAwayFranchise()
    {
        var result = _sut.GetSpreadWinnerFranchiseSeasonId(
            AwayFranchiseSeasonId, HomeFranchiseSeasonId,
            awayScore: 17, homeScore: 21, spread: -7m);

        result.Should().Be(AwayFranchiseSeasonId);
    }

    [Fact]
    public void GetSpreadWinner_WhenExactSpread_ReturnsPush()
    {
        var result = _sut.GetSpreadWinnerFranchiseSeasonId(
            AwayFranchiseSeasonId, HomeFranchiseSeasonId,
            awayScore: 17, homeScore: 24, spread: -7m);

        result.Should().Be(Guid.Empty);
    }

    [Fact]
    public void GetSpreadWinner_WhenAwayFavored_CalculatesCorrectly()
    {
        var result = _sut.GetSpreadWinnerFranchiseSeasonId(
            AwayFranchiseSeasonId, HomeFranchiseSeasonId,
            awayScore: 31, homeScore: 21, spread: 3.5m);

        result.Should().Be(AwayFranchiseSeasonId);
    }

    #endregion

    #region EnrichOddsResults

    [Fact]
    public void EnrichOddsResults_SetsWinnerForAllProviders()
    {
        var odds = new List<CompetitionOdds>
        {
            CreateOdds("provider-1", "ESPN Bet", spread: -7m, overUnder: 45.5m),
            CreateOdds("provider-2", "DraftKings", spread: -6.5m, overUnder: 44.5m),
            CreateOdds("provider-3", "FanDuel", spread: -7.5m, overUnder: 46.0m)
        };

        _sut.EnrichOddsResults(odds, AwayFranchiseSeasonId, HomeFranchiseSeasonId, awayScore: 14, homeScore: 28);

        foreach (var o in odds)
        {
            o.WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
            o.FinalizedUtc.Should().NotBeNull();
        }
    }

    [Fact]
    public void EnrichOddsResults_ComputesDifferentAtsResults_PerProvider()
    {
        var odds = new List<CompetitionOdds>
        {
            CreateOdds("provider-1", "ESPN Bet", spread: -7m, overUnder: 45.5m),
            CreateOdds("provider-2", "DraftKings", spread: -14.5m, overUnder: 45.5m)
        };

        _sut.EnrichOddsResults(odds, AwayFranchiseSeasonId, HomeFranchiseSeasonId, awayScore: 14, homeScore: 28);

        odds[0].AtsWinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        odds[1].AtsWinnerFranchiseSeasonId.Should().Be(AwayFranchiseSeasonId);
    }

    [Fact]
    public void EnrichOddsResults_ComputesDifferentOverUnderResults_PerProvider()
    {
        var odds = new List<CompetitionOdds>
        {
            CreateOdds("provider-1", "ESPN Bet", spread: -7m, overUnder: 40.0m),
            CreateOdds("provider-2", "DraftKings", spread: -7m, overUnder: 45.0m)
        };

        _sut.EnrichOddsResults(odds, AwayFranchiseSeasonId, HomeFranchiseSeasonId, awayScore: 14, homeScore: 28);

        odds[0].OverUnderResult.Should().Be(OverUnderResult.Over);
        odds[1].OverUnderResult.Should().Be(OverUnderResult.Under);
    }

    [Fact]
    public void EnrichOddsResults_WhenTie_DoesNotSetWinner()
    {
        var odds = new List<CompetitionOdds>
        {
            CreateOdds("provider-1", "ESPN Bet", spread: -3m, overUnder: 42.0m)
        };

        _sut.EnrichOddsResults(odds, AwayFranchiseSeasonId, HomeFranchiseSeasonId, awayScore: 21, homeScore: 21);

        odds[0].WinnerFranchiseSeasonId.Should().BeNull();
        odds[0].OverUnderResult.Should().Be(OverUnderResult.Push);
    }

    [Fact]
    public void EnrichOddsResults_WhenNoSpreadOrOverUnder_OnlySetsWinnerAndTimestamp()
    {
        var odds = new List<CompetitionOdds>
        {
            CreateOdds("provider-1", "ESPN Bet", spread: null, overUnder: null)
        };

        _sut.EnrichOddsResults(odds, AwayFranchiseSeasonId, HomeFranchiseSeasonId, awayScore: 14, homeScore: 28);

        odds[0].WinnerFranchiseSeasonId.Should().Be(HomeFranchiseSeasonId);
        odds[0].AtsWinnerFranchiseSeasonId.Should().BeNull();
        odds[0].OverUnderResult.Should().Be(OverUnderResult.None);
        odds[0].FinalizedUtc.Should().NotBeNull();
    }

    #endregion

    #region Helpers

    private static FootballContest CreateContest(Guid contestId) => new()
    {
        Id = contestId,
        Name = "Test Game",
        ShortName = "TST",
        StartDateUtc = DateTime.UtcNow,
        Sport = Sport.FootballNcaa,
        SeasonYear = 2024,
        AwayTeamFranchiseSeasonId = AwayFranchiseSeasonId,
        HomeTeamFranchiseSeasonId = HomeFranchiseSeasonId
    };

    private static FootballCompetitionCompetitor CreateCompetitor(
        Guid competitionId, Guid franchiseSeasonId, string homeAway) => new()
    {
        Id = Guid.NewGuid(),
        CompetitionId = competitionId,
        FranchiseSeasonId = franchiseSeasonId,
        HomeAway = homeAway,
        Order = homeAway == "home" ? 1 : 0
    };

    private async Task<(Guid ContestId, Guid CompetitionId)> SeedCompetitionWithStatus(string statusTypeName)
    {
        var contestId = Guid.NewGuid();
        var competitionId = Guid.NewGuid();
        var contest = CreateContest(contestId);
        var competition = new FootballCompetition
        {
            Id = competitionId,
            ContestId = contestId,
            Contest = contest,
            Status = new FootballCompetitionStatus
            {
                Id = Guid.NewGuid(),
                CompetitionId = competitionId,
                StatusTypeName = statusTypeName
            },
            Competitors = new List<CompetitionCompetitorBase>
            {
                CreateCompetitor(competitionId, AwayFranchiseSeasonId, "away"),
                CreateCompetitor(competitionId, HomeFranchiseSeasonId, "home")
            }
        };

        FootballDataContext.Contests.Add(contest);
        FootballDataContext.Competitions.Add(competition);
        await FootballDataContext.SaveChangesAsync();

        return (contestId, competitionId);
    }

    private async Task SeedCompetitorScores(Guid competitionId, double awayScore, double homeScore)
    {
        var competition = await FootballDataContext.Competitions
            .Include(c => c.Competitors)
            .FirstAsync(c => c.Id == competitionId);

        var away = competition.Competitors.First(c => c.HomeAway == "away");
        var home = competition.Competitors.First(c => c.HomeAway == "home");

        FootballDataContext.CompetitionCompetitorScores.AddRange(
            new CompetitionCompetitorScore
            {
                Id = Guid.NewGuid(),
                CompetitionCompetitorId = away.Id,
                Value = awayScore,
                DisplayValue = awayScore.ToString(),
                Winner = awayScore > homeScore,
                SourceId = "1",
                SourceDescription = "Final"
            },
            new CompetitionCompetitorScore
            {
                Id = Guid.NewGuid(),
                CompetitionCompetitorId = home.Id,
                Value = homeScore,
                DisplayValue = homeScore.ToString(),
                Winner = homeScore > awayScore,
                SourceId = "1",
                SourceDescription = "Final"
            });
        await FootballDataContext.SaveChangesAsync();
    }

    private static FootballCompetitionPlay CreatePlay(
        Guid competitionId, bool scoringPlay, int awayScore, int homeScore, int period, double clock) => new()
    {
        Id = Guid.NewGuid(),
        CompetitionId = competitionId,
        ScoringPlay = scoringPlay,
        AwayScore = awayScore,
        HomeScore = homeScore,
        PeriodNumber = period,
        ClockValue = clock,
        EspnId = Guid.NewGuid().ToString()[..8],
        SequenceNumber = "1",
        Text = "Test play",
        TypeId = "1",
        Type = PlayType.Unknown,
        Modified = DateTime.UtcNow
    };

    private static CompetitionOdds CreateOdds(
        string providerId,
        string providerName,
        decimal? spread,
        decimal? overUnder) => new()
    {
        Id = Guid.NewGuid(),
        CompetitionId = Guid.NewGuid(),
        ProviderRef = new Uri("https://example.com/odds"),
        ProviderId = providerId,
        ProviderName = providerName,
        Spread = spread,
        OverUnder = overUnder
    };

    #endregion
}
