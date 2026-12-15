using System.Text.RegularExpressions;

using SportsData.Core.Dtos.Canonical;

namespace SportsData.Producer.Application.Seasons.Queries.GetCfpBracket;

/// <summary>
/// One CFP game as read from the database: the ESPN event note that names
/// the round, and the teams known so far (TBD placeholders already left out).
/// </summary>
public record CfpGame(
    Guid ContestId,
    string Headline,
    DateTime StartDateUtc,
    bool IsFinal,
    IReadOnlyList<CfpBracketTeamDto> Teams);

/// <summary>
/// Arranges a season's CFP games into bracket order.
///
/// <para>
/// ESPN publishes no seeds and no bracket links (<c>bracketAvailable</c> is
/// false on every CFP game), so the structure comes from two facts:
/// the event note names the round ("College Football Playoff Quarterfinal at
/// the Vrbo Fiesta Bowl"), and the rank ESPN puts on each team in a CFP game
/// is its playoff seed, not its poll rank (2025: Tulane ranked 20 played as
/// seed 11, James Madison ranked 24 as seed 12).
/// </para>
///
/// <para>
/// 12-team format: first round 5v12, 6v11, 7v10, 8v9 at the better seed;
/// seeds 1-4 host the quarterfinals against those winners (1 gets 8/9,
/// 2 gets 7/10, 3 gets 6/11, 4 gets 5/12); the 1 and 4 quarterfinals meet in
/// one semifinal, 2 and 3 in the other. Bracket order top to bottom is the
/// 1/4 half then the 2/3 half. The 4-team era (2014-2023) has only
/// semifinals (1v4, 2v3) and the title game, which the same halves cover.
/// </para>
/// </summary>
public static class CfpBracketBuilder
{
    private const string CfpHeadlinePrefix = "College Football Playoff";

    // Quarterfinal host seeds in bracket order: the 1/4 half, then the 2/3 half.
    private static readonly int[] QuarterfinalHostOrder = [1, 4, 2, 3];

    // First-round games keyed by their better seed, in the same bracket order
    // (8/9 feeds 1, 5/12 feeds 4, 7/10 feeds 2, 6/11 feeds 3).
    private static readonly int[] FirstRoundOrder = [8, 5, 7, 6];

    private static readonly HashSet<int> TopHalfSeeds = [1, 4, 5, 8, 9, 12];

    private static readonly Regex BowlNamePattern = new(" at the (?<bowl>.+?)(?: - .*)?$", RegexOptions.Compiled);

    private enum Round { FirstRound, Quarterfinal, Semifinal, Championship }

    private enum Half { Top, Bottom }

    public static bool IsCfpHeadline(string? headline) =>
        headline is not null && headline.StartsWith(CfpHeadlinePrefix, StringComparison.OrdinalIgnoreCase);

    public static CfpBracketDto Build(int seasonYear, IEnumerable<CfpGame> games)
    {
        var byRound = games
            .Select(g => (Game: g, Round: ParseRound(g.Headline)))
            .Where(x => x.Round is not null)
            .GroupBy(x => x.Round!.Value)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Game).OrderBy(x => x.StartDateUtc).ToList());

        var firstRound = BuildFirstRound(byRound.GetValueOrDefault(Round.FirstRound) ?? []);
        var (quarterfinals, quarterfinalsByHost) = BuildQuarterfinals(byRound.GetValueOrDefault(Round.Quarterfinal) ?? []);
        var (semifinals, semifinalsByHalf) = BuildSemifinals(byRound.GetValueOrDefault(Round.Semifinal) ?? [], quarterfinalsByHost);
        var championship = BuildChampionship(byRound.GetValueOrDefault(Round.Championship)?.FirstOrDefault(), semifinalsByHalf);

        return new CfpBracketDto
        {
            SeasonYear = seasonYear,
            FirstRound = firstRound,
            Quarterfinals = quarterfinals,
            Semifinals = semifinals,
            Championship = championship
        };
    }

    private static List<CfpBracketGameDto> BuildFirstRound(List<CfpGame> games)
    {
        return games
            .OrderBy(g => OrderIndex(FirstRoundOrder, g.Teams.Count == 0 ? null : g.Teams.Min(t => t.Seed)))
            .ThenBy(g => g.StartDateUtc)
            .Select(g =>
            {
                var teams = g.Teams.OrderBy(t => t.Seed).ToList();
                return ToGame(g, teams.ElementAtOrDefault(0), teams.ElementAtOrDefault(1), null, null);
            })
            .ToList();
    }

    private static (List<CfpBracketGameDto> Games, Dictionary<int, CfpBracketGameDto> ByHost) BuildQuarterfinals(
        List<CfpGame> games)
    {
        var byHost = new Dictionary<int, CfpBracketGameDto>();
        var ordered = new List<(int Order, DateTime Start, CfpBracketGameDto Game)>();

        foreach (var g in games)
        {
            var host = g.Teams.Where(t => t.Seed <= 4).OrderBy(t => t.Seed).FirstOrDefault();
            var opponent = g.Teams.FirstOrDefault(t => t.FranchiseSeasonId != host?.FranchiseSeasonId);

            string? opponentSource = host is null
                ? null
                : $"Winner {9 - host.Seed}/{8 + host.Seed}";

            var game = ToGame(g, host ?? opponent, host is null ? null : opponent, null, opponent is null ? opponentSource : null);

            if (host is not null)
                byHost.TryAdd(host.Seed, game);

            ordered.Add((OrderIndex(QuarterfinalHostOrder, host?.Seed), g.StartDateUtc, game));
        }

        return (ordered.OrderBy(x => x.Order).ThenBy(x => x.Start).Select(x => x.Game).ToList(), byHost);
    }

    private static (List<CfpBracketGameDto> Games, Dictionary<Half, CfpBracketGameDto> ByHalf) BuildSemifinals(
        List<CfpGame> games,
        Dictionary<int, CfpBracketGameDto> quarterfinalsByHost)
    {
        // Which half each semifinal belongs to, from any team already in it.
        var halves = games.Select(g => (Game: g, Half: g.Teams.Count == 0 ? (Half?)null : HalfOf(g.Teams[0].Seed))).ToList();

        // With one half known, the other semifinal is the other half.
        if (halves.Count == 2 && halves.Count(x => x.Half is not null) == 1)
        {
            var known = halves.Single(x => x.Half is not null).Half!.Value;
            halves = halves.Select(x => x.Half is null ? (x.Game, (Half?)Other(known)) : x).ToList();
        }

        var byHalf = new Dictionary<Half, CfpBracketGameDto>();
        var ordered = new List<(int Order, DateTime Start, CfpBracketGameDto Game)>();

        foreach (var (g, half) in halves)
        {
            CfpBracketGameDto game;

            if (half is null)
            {
                var teams = g.Teams.OrderBy(t => t.Seed).ToList();
                game = ToGame(g, teams.ElementAtOrDefault(0), teams.ElementAtOrDefault(1), null, null);
            }
            else
            {
                // Top slot is the 1 (or 2) quarterfinal's winner, bottom the 4 (or 3).
                var hosts = half == Half.Top ? (Upper: 1, Lower: 4) : (Upper: 2, Lower: 3);
                var upperQf = quarterfinalsByHost.GetValueOrDefault(hosts.Upper);
                var lowerQf = quarterfinalsByHost.GetValueOrDefault(hosts.Lower);

                // A team's seed fixes the quarterfinal it came through.
                var upper = g.Teams.FirstOrDefault(t => SeedFeeds(hosts.Upper, t.Seed));
                var lower = g.Teams.FirstOrDefault(t => SeedFeeds(hosts.Lower, t.Seed));

                game = ToGame(
                    g,
                    upper,
                    lower,
                    upper is null ? WinnerOf(upperQf) : null,
                    lower is null ? WinnerOf(lowerQf) : null);

                byHalf.TryAdd(half.Value, game);
            }

            ordered.Add((half is null ? int.MaxValue : (int)half.Value, g.StartDateUtc, game));
        }

        return (ordered.OrderBy(x => x.Order).ThenBy(x => x.Start).Select(x => x.Game).ToList(), byHalf);
    }

    private static CfpBracketGameDto? BuildChampionship(CfpGame? game, Dictionary<Half, CfpBracketGameDto> semifinalsByHalf)
    {
        if (game is null)
            return null;

        var top = game.Teams.FirstOrDefault(t => HalfOf(t.Seed) == Half.Top);
        var bottom = game.Teams.FirstOrDefault(t => HalfOf(t.Seed) == Half.Bottom);

        return ToGame(
            game,
            top,
            bottom,
            top is null ? WinnerOf(semifinalsByHalf.GetValueOrDefault(Half.Top)) : null,
            bottom is null ? WinnerOf(semifinalsByHalf.GetValueOrDefault(Half.Bottom)) : null);
    }

    private static Round? ParseRound(string headline)
    {
        if (!IsCfpHeadline(headline))
            return null;

        if (headline.Contains("National Championship", StringComparison.OrdinalIgnoreCase))
            return Round.Championship;
        if (headline.Contains("Semifinal", StringComparison.OrdinalIgnoreCase))
            return Round.Semifinal;
        if (headline.Contains("Quarterfinal", StringComparison.OrdinalIgnoreCase))
            return Round.Quarterfinal;
        if (headline.Contains("First Round", StringComparison.OrdinalIgnoreCase))
            return Round.FirstRound;

        return null;
    }

    private static string? ParseBowlName(string headline)
    {
        var match = BowlNamePattern.Match(headline);
        return match.Success ? match.Groups["bowl"].Value.Trim() : null;
    }

    private static CfpBracketGameDto ToGame(
        CfpGame game,
        CfpBracketTeamDto? team1,
        CfpBracketTeamDto? team2,
        string? team1Source,
        string? team2Source) => new()
    {
        ContestId = game.ContestId,
        BowlName = ParseBowlName(game.Headline),
        StartDateUtc = game.StartDateUtc,
        IsFinal = game.IsFinal,
        Team1 = team1,
        Team2 = team2,
        Team1Source = team1Source,
        Team2Source = team2Source
    };

    private static Half HalfOf(int seed) => TopHalfSeeds.Contains(seed) ? Half.Top : Half.Bottom;

    private static Half Other(Half half) => half == Half.Top ? Half.Bottom : Half.Top;

    // Seeds that reach the quarterfinal hosted by this seed.
    private static bool SeedFeeds(int host, int seed) => seed == host || seed == 9 - host || seed == 8 + host;

    private static string? WinnerOf(CfpBracketGameDto? game) =>
        game is null ? null : $"Winner {game.BowlName ?? "TBD"}";

    private static int OrderIndex(int[] order, int? seed)
    {
        if (seed is null)
            return int.MaxValue;
        var index = Array.IndexOf(order, seed.Value);
        return index < 0 ? int.MaxValue : index;
    }
}
