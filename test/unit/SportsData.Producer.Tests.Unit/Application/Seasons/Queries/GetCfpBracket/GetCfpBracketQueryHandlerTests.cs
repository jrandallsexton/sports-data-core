using AutoFixture;

using FluentAssertions;

using SportsData.Core.Common;
using SportsData.Producer.Application.Seasons.Queries.GetCfpBracket;
using SportsData.Producer.Infrastructure.Data.Entities;
using SportsData.Producer.Infrastructure.Data.Football.Entities;

using Xunit;

namespace SportsData.Producer.Tests.Unit.Application.Seasons.Queries.GetCfpBracket;

public class GetCfpBracketQueryHandlerTests : ProducerTestBase<GetCfpBracketQueryHandler>
{
    private const int SeasonYear = 2026;
    private const int TbdRank = 99;

    [Fact]
    public async Task ExecuteAsync_ReadsCfpGamesAndLeavesOutTbdTeams()
    {
        var byu = SeedTeam("BYU", "byu-cougars");
        var indiana = SeedTeam("Indiana", "indiana-hoosiers");
        var utah = SeedTeam("Utah", "utah-utes");
        var tbd = SeedTeam("TBD", "tbd");

        var firstRound = SeedGame(home: byu, away: indiana, "College Football Playoff First Round Game",
            homeScore: 17, awayScore: 24, winner: indiana);
        SeedCompetitor(firstRound, byu, "home", 8);
        SeedCompetitor(firstRound, indiana, "away", 9);

        // Unplayed: the contest carries 0-0 until it is final.
        var quarterfinal = SeedGame(home: utah, away: tbd, "College Football Playoff Quarterfinal at the Vrbo Fiesta Bowl",
            homeScore: 0, awayScore: 0);
        SeedCompetitor(quarterfinal, utah, "home", 2);
        SeedCompetitor(quarterfinal, tbd, "away", TbdRank);

        await FootballDataContext.SaveChangesAsync();

        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery(SeasonYear));

        result.IsSuccess.Should().BeTrue();
        var bracket = result.Value;

        var game = bracket.FirstRound.Should().ContainSingle().Subject;
        game.IsFinal.Should().BeTrue();
        game.Team1!.Name.Should().Be("BYU");
        game.Team1.Seed.Should().Be(8);
        game.Team1.Slug.Should().Be("byu-cougars");
        game.Team1.Score.Should().Be(17);
        game.Team1.IsWinner.Should().BeFalse();
        game.Team2!.Name.Should().Be("Indiana");
        game.Team2.Score.Should().Be(24);
        game.Team2.IsWinner.Should().BeTrue();

        var qf = bracket.Quarterfinals.Should().ContainSingle().Subject;
        qf.BowlName.Should().Be("Vrbo Fiesta Bowl");
        qf.Team1!.Name.Should().Be("Utah");
        qf.IsFinal.Should().BeFalse();
        qf.Team1.Score.Should().BeNull();
        qf.Team2.Should().BeNull();
        qf.Team2Source.Should().Be("Winner 7/10");
    }

    [Fact]
    public async Task ExecuteAsync_UsesTheNewestEventNote()
    {
        var a = SeedTeam("Georgia", "georgia-bulldogs");
        var b = SeedTeam("Wake Forest", "wake-forest-demon-deacons");

        var competition = SeedGame(home: a, away: b, "Old Bowl Name", noteCreatedUtc: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        AddNote(competition, "College Football Playoff Semifinal at the Allstate Sugar Bowl", new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));
        SeedCompetitor(competition, a, "home", 1);
        SeedCompetitor(competition, b, "away", 4);

        await FootballDataContext.SaveChangesAsync();

        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery(SeasonYear));

        result.Value.Semifinals.Should().ContainSingle()
            .Which.BowlName.Should().Be("Allstate Sugar Bowl");
    }

    [Fact]
    public async Task ExecuteAsync_IgnoresOtherSeasonsAndNonCfpGames()
    {
        var a = SeedTeam("Georgia", "georgia-bulldogs");
        var b = SeedTeam("Iowa State", "iowa-state-cyclones");

        var bowl = SeedGame(home: a, away: b, "Ethos Citrus Bowl");
        SeedCompetitor(bowl, a, "home", 5);
        SeedCompetitor(bowl, b, "away", 20);

        var lastYear = SeedGame(home: a, away: b, "College Football Playoff First Round Game", seasonYear: SeasonYear - 1);
        SeedCompetitor(lastYear, a, "home", 5);
        SeedCompetitor(lastYear, b, "away", 12);

        await FootballDataContext.SaveChangesAsync();

        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery(SeasonYear));

        result.IsSuccess.Should().BeTrue();
        result.Value.SeasonYear.Should().Be(SeasonYear);
        result.Value.FirstRound.Should().BeEmpty();
        result.Value.Quarterfinals.Should().BeEmpty();
        result.Value.Semifinals.Should().BeEmpty();
        result.Value.Championship.Should().BeNull();
    }

    private FranchiseSeason SeedTeam(string location, string slug)
    {
        var franchise = Fixture.Build<Franchise>()
            .OmitAutoProperties()
            .With(x => x.Id, Guid.NewGuid())
            .With(x => x.Name, location)
            .With(x => x.Location, location)
            .With(x => x.DisplayName, location)
            .With(x => x.DisplayNameShort, location)
            .With(x => x.ColorCodeHex, "000000")
            .With(x => x.Slug, slug)
            .With(x => x.Sport, Sport.FootballNcaa)
            .Create();
        FootballDataContext.Franchises.Add(franchise);

        var fs = Fixture.Build<FranchiseSeason>()
            .OmitAutoProperties()
            .With(x => x.Id, Guid.NewGuid())
            .With(x => x.FranchiseId, franchise.Id)
            .With(x => x.SeasonYear, SeasonYear)
            .With(x => x.Name, location)
            .With(x => x.DisplayName, location)
            .With(x => x.DisplayNameShort, location)
            .With(x => x.Abbreviation, location[..Math.Min(4, location.Length)].ToUpperInvariant())
            .With(x => x.Location, location)
            .With(x => x.Slug, $"{slug}-{SeasonYear}")
            .With(x => x.ColorCodeHex, "000000")
            .Create();
        FootballDataContext.FranchiseSeasons.Add(fs);
        return fs;
    }

    private Guid SeedGame(
        FranchiseSeason home,
        FranchiseSeason away,
        string headline,
        int? homeScore = null,
        int? awayScore = null,
        FranchiseSeason winner = null,
        int seasonYear = SeasonYear,
        DateTime? noteCreatedUtc = null)
    {
        var start = new DateTime(seasonYear, 12, 19, 1, 0, 0, DateTimeKind.Utc);

        var contest = Fixture.Build<FootballContest>()
            .OmitAutoProperties()
            .With(x => x.Id, Guid.NewGuid())
            .With(x => x.HomeTeamFranchiseSeasonId, home.Id)
            .With(x => x.AwayTeamFranchiseSeasonId, away.Id)
            .With(x => x.SeasonYear, seasonYear)
            .With(x => x.StartDateUtc, start)
            .With(x => x.HomeScore, homeScore)
            .With(x => x.AwayScore, awayScore)
            .With(x => x.WinnerFranchiseSeasonId, winner?.Id)
            .With(x => x.FinalizedUtc, winner is null ? null : start.AddHours(4))
            .With(x => x.Name, "Game")
            .With(x => x.ShortName, "G")
            .With(x => x.Sport, Sport.FootballNcaa)
            .Create();
        FootballDataContext.Contests.Add(contest);

        var competition = Fixture.Build<FootballCompetition>()
            .OmitAutoProperties()
            .With(x => x.Id, Guid.NewGuid())
            .With(x => x.ContestId, contest.Id)
            .With(x => x.Notes, new List<CompetitionNote>())
            .Create();
        FootballDataContext.Competitions.Add(competition);

        AddNote(competition.Id, headline, noteCreatedUtc ?? start.AddDays(-30));
        return competition.Id;
    }

    private void AddNote(Guid competitionId, string headline, DateTime createdUtc)
    {
        FootballDataContext.Set<CompetitionNote>().Add(new CompetitionNote
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            Type = "event",
            Headline = headline,
            CreatedUtc = createdUtc
        });
    }

    private void SeedCompetitor(Guid competitionId, FranchiseSeason team, string homeAway, int rank)
    {
        FootballDataContext.CompetitionCompetitors.Add(new FootballCompetitionCompetitor
        {
            Id = Guid.NewGuid(),
            CompetitionId = competitionId,
            FranchiseSeasonId = team.Id,
            HomeAway = homeAway,
            CuratedRankCurrent = rank
        });
    }
}
