using FluentAssertions;

using SportsData.Core.Dtos.Canonical;
using SportsData.Producer.Application.Seasons.Queries.GetCfpBracket;

using Xunit;

namespace SportsData.Producer.Tests.Unit.Application.Seasons.Queries.GetCfpBracket;

public class CfpBracketBuilderTests
{
    private const string FirstRound = "College Football Playoff First Round Game";

    private static readonly Dictionary<string, Guid> Ids = new();

    private static Guid IdOf(string name)
    {
        if (!Ids.TryGetValue(name, out var id))
            Ids[name] = id = Guid.NewGuid();
        return id;
    }

    private static CfpBracketTeamDto Team(int seed, string name, int? score = null, bool winner = false) => new()
    {
        FranchiseSeasonId = IdOf(name),
        Seed = seed,
        Name = name,
        Score = score,
        IsWinner = winner
    };

    private static CfpGame Game(string headline, DateTime start, params CfpBracketTeamDto[] teams) =>
        new(Guid.NewGuid(), headline, start, teams.Any(t => t.IsWinner), teams);

    private static DateTime Utc(int year, int month, int day, int hour = 0) =>
        new(year, month, day, hour, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// The 2025 bracket: games, teams and seeds as prod holds them
    /// (2026-12-15); scores are illustrative. Games are passed in kickoff
    /// order, which is not bracket order.
    /// </summary>
    private static List<CfpGame> Season2025() =>
    [
        Game(FirstRound, Utc(2025, 12, 20, 1), Team(8, "Oklahoma", 24), Team(9, "Alabama", 34, true)),
        Game(FirstRound, Utc(2025, 12, 20, 17), Team(7, "Texas A&M", 3), Team(10, "Miami", 10, true)),
        Game(FirstRound, Utc(2025, 12, 20, 20), Team(6, "Ole Miss", 41, true), Team(11, "Tulane", 10)),
        Game(FirstRound, Utc(2025, 12, 21), Team(5, "Oregon", 51, true), Team(12, "James Madison", 34)),
        Game("College Football Playoff Quarterfinal at the Goodyear Cotton Bowl Classic", Utc(2026, 1, 1),
            Team(2, "Ohio State", 14), Team(10, "Miami", 24, true)),
        Game("College Football Playoff Quarterfinal at the Capital One Orange Bowl", Utc(2026, 1, 1, 17),
            Team(4, "Texas Tech", 0), Team(5, "Oregon", 23, true)),
        Game("College Football Playoff Quarterfinal at the Rose Bowl Presented by Prudential", Utc(2026, 1, 1, 21),
            Team(1, "Indiana", 38, true), Team(9, "Alabama", 3)),
        Game("College Football Playoff Quarterfinal at the Allstate Sugar Bowl", Utc(2026, 1, 2, 1),
            Team(3, "Georgia", 34), Team(6, "Ole Miss", 39, true)),
        Game("College Football Playoff Semifinal at the Vrbo Fiesta Bowl", Utc(2026, 1, 9),
            Team(6, "Ole Miss", 27), Team(10, "Miami", 31, true)),
        Game("College Football Playoff Semifinal at the Chick-fil-A Peach Bowl", Utc(2026, 1, 10),
            Team(1, "Indiana", 56, true), Team(5, "Oregon", 22)),
        Game("College Football Playoff National Championship Presented by AT&T", Utc(2026, 1, 20),
            Team(10, "Miami", 21), Team(1, "Indiana", 27, true))
    ];

    [Fact]
    public void Build_CompletedBracket_PutsEveryRoundInBracketOrder()
    {
        var bracket = CfpBracketBuilder.Build(2025, Season2025());

        bracket.SeasonYear.Should().Be(2025);

        bracket.FirstRound.Select(g => (g.Team1!.Seed, g.Team2!.Seed))
            .Should().Equal((8, 9), (5, 12), (7, 10), (6, 11));

        bracket.Quarterfinals.Select(g => (g.Team1!.Name, g.Team2!.Name))
            .Should().Equal(
                ("Indiana", "Alabama"),
                ("Texas Tech", "Oregon"),
                ("Ohio State", "Miami"),
                ("Georgia", "Ole Miss"));

        bracket.Quarterfinals.Select(g => g.BowlName)
            .Should().Equal("Rose Bowl Presented by Prudential", "Capital One Orange Bowl",
                "Goodyear Cotton Bowl Classic", "Allstate Sugar Bowl");

        // 1/4 half first; within it the 1 quarterfinal's side is the top slot.
        bracket.Semifinals.Select(g => (g.Team1!.Name, g.Team2!.Name, g.BowlName))
            .Should().Equal(
                ("Indiana", "Oregon", "Chick-fil-A Peach Bowl"),
                ("Miami", "Ole Miss", "Vrbo Fiesta Bowl"));

        bracket.Championship!.Team1!.Name.Should().Be("Indiana");
        bracket.Championship.Team2!.Name.Should().Be("Miami");
        bracket.Championship.BowlName.Should().BeNull();
        bracket.Championship.Team1.IsWinner.Should().BeTrue();
        bracket.Championship.IsFinal.Should().BeTrue();
    }

    [Fact]
    public void Build_CompletedBracket_HasNoSourceLabels()
    {
        var bracket = CfpBracketBuilder.Build(2025, Season2025());

        var games = bracket.FirstRound.Concat(bracket.Quarterfinals).Concat(bracket.Semifinals).Append(bracket.Championship!);
        games.Should().OnlyContain(g => g.Team1Source == null && g.Team2Source == null);
    }

    [Fact]
    public void Build_BeforeFirstRound_LabelsTbdQuarterfinalSlotsAndLeavesLaterRoundsUnlabelled()
    {
        // 2026 as of 2026-12-15: first round set, quarterfinal hosts known.
        var games = new List<CfpGame>
        {
            Game(FirstRound, Utc(2026, 12, 19, 1), Team(8, "BYU"), Team(9, "Indiana")),
            Game(FirstRound, Utc(2026, 12, 19, 17), Team(6, "Tennessee"), Team(11, "Iowa")),
            Game(FirstRound, Utc(2026, 12, 19, 20), Team(5, "Texas"), Team(12, "Boise State")),
            Game(FirstRound, Utc(2026, 12, 20), Team(7, "Miami"), Team(10, "Texas Tech")),
            Game("College Football Playoff Quarterfinal at the Vrbo Fiesta Bowl", Utc(2026, 12, 31), Team(2, "Utah")),
            Game("College Football Playoff Quarterfinal at the Goodyear Cotton Bowl Classic", Utc(2027, 1, 1, 17), Team(3, "Notre Dame")),
            Game("College Football Playoff Quarterfinal at the Chick-fil-A Peach Bowl", Utc(2027, 1, 1, 21), Team(1, "Georgia")),
            Game("College Football Playoff Quarterfinal at the Rose Bowl Presented by Prudential", Utc(2027, 1, 2, 1), Team(4, "Wake Forest")),
            Game("College Football Playoff Semifinal at the Capital One Orange Bowl", Utc(2027, 1, 15)),
            Game("College Football Playoff Semifinal at the Allstate Sugar Bowl", Utc(2027, 1, 16)),
            Game("College Football Playoff National Championship Presented by AT&T", Utc(2027, 1, 26))
        };

        var bracket = CfpBracketBuilder.Build(2026, games);

        bracket.FirstRound.Select(g => g.Team1!.Name)
            .Should().Equal("BYU", "Texas", "Miami", "Tennessee");

        bracket.Quarterfinals.Select(g => (g.Team1!.Name, g.Team2, g.Team2Source))
            .Should().Equal(
                ("Georgia", null, "Winner 8/9"),
                ("Wake Forest", null, "Winner 5/12"),
                ("Utah", null, "Winner 7/10"),
                ("Notre Dame", null, "Winner 6/11"));

        // Neither semifinal has a team yet, so which half each one is stays unknown.
        bracket.Semifinals.Should().HaveCount(2);
        bracket.Semifinals.Select(g => g.BowlName).Should().Equal("Capital One Orange Bowl", "Allstate Sugar Bowl");
        bracket.Semifinals.Should().OnlyContain(g => g.Team1 == null && g.Team2 == null
                                                     && g.Team1Source == null && g.Team2Source == null);

        bracket.Championship!.Team1Source.Should().BeNull();
        bracket.Championship.Team2Source.Should().BeNull();
    }

    [Fact]
    public void Build_OneSemifinalTeamKnown_PlacesBothSemifinalsAndLabelsTheirTbdSlots()
    {
        var games = new List<CfpGame>
        {
            Game("College Football Playoff Quarterfinal at the Vrbo Fiesta Bowl", Utc(2026, 12, 31), Team(2, "Utah")),
            Game("College Football Playoff Quarterfinal at the Goodyear Cotton Bowl Classic", Utc(2027, 1, 1, 17), Team(3, "Notre Dame")),
            Game("College Football Playoff Quarterfinal at the Chick-fil-A Peach Bowl", Utc(2027, 1, 1, 21), Team(1, "Georgia", 30, true), Team(9, "Indiana", 20)),
            Game("College Football Playoff Quarterfinal at the Rose Bowl Presented by Prudential", Utc(2027, 1, 2, 1), Team(4, "Wake Forest")),
            // Earlier semifinal is the 2/3 half; ESPN has slotted Georgia into the later one.
            Game("College Football Playoff Semifinal at the Capital One Orange Bowl", Utc(2027, 1, 15)),
            Game("College Football Playoff Semifinal at the Allstate Sugar Bowl", Utc(2027, 1, 16), Team(1, "Georgia")),
            Game("College Football Playoff National Championship Presented by AT&T", Utc(2027, 1, 26))
        };

        var bracket = CfpBracketBuilder.Build(2026, games);

        var top = bracket.Semifinals[0];
        top.BowlName.Should().Be("Allstate Sugar Bowl");
        top.Team1!.Name.Should().Be("Georgia");
        top.Team2.Should().BeNull();
        top.Team2Source.Should().Be("Winner Rose Bowl Presented by Prudential");

        var bottom = bracket.Semifinals[1];
        bottom.BowlName.Should().Be("Capital One Orange Bowl");
        bottom.Team1Source.Should().Be("Winner Vrbo Fiesta Bowl");
        bottom.Team2Source.Should().Be("Winner Goodyear Cotton Bowl Classic");

        bracket.Championship!.Team1Source.Should().Be("Winner Allstate Sugar Bowl");
        bracket.Championship.Team2Source.Should().Be("Winner Capital One Orange Bowl");
    }

    [Fact]
    public void Build_FourTeamFormat_OrdersSemifinalsOneFourThenTwoThree()
    {
        var games = new List<CfpGame>
        {
            Game("College Football Playoff Semifinal at the Allstate Sugar Bowl", Utc(2024, 1, 1, 17), Team(1, "Michigan"), Team(4, "Alabama")),
            Game("College Football Playoff Semifinal at the Rose Bowl Game", Utc(2024, 1, 1, 1), Team(2, "Washington"), Team(3, "Texas")),
            Game("College Football Playoff National Championship Presented by AT&T", Utc(2024, 1, 9), Team(2, "Washington"), Team(1, "Michigan"))
        };

        var bracket = CfpBracketBuilder.Build(2023, games);

        bracket.FirstRound.Should().BeEmpty();
        bracket.Quarterfinals.Should().BeEmpty();
        bracket.Semifinals.Select(g => (g.Team1!.Seed, g.Team2!.Seed)).Should().Equal((1, 4), (2, 3));
        bracket.Championship!.Team1!.Name.Should().Be("Michigan");
        bracket.Championship.Team2!.Name.Should().Be("Washington");
    }

    [Fact]
    public void Build_IgnoresGamesThatAreNotCfpRounds()
    {
        var games = new List<CfpGame>
        {
            Game("Ethos Citrus Bowl", Utc(2026, 12, 31), Team(1, "Georgia")),
            Game("College Football Playoff Selection Show", Utc(2026, 12, 6))
        };

        var bracket = CfpBracketBuilder.Build(2026, games);

        bracket.FirstRound.Should().BeEmpty();
        bracket.Quarterfinals.Should().BeEmpty();
        bracket.Semifinals.Should().BeEmpty();
        bracket.Championship.Should().BeNull();
    }
}
