using Microsoft.EntityFrameworkCore;

using SportsData.Core.Common;
using SportsData.Core.Dtos.Canonical;
using SportsData.Producer.Application.Logos;
using SportsData.Producer.Infrastructure.Data.Common;
using SportsData.Producer.Infrastructure.Data.Entities.Contracts;
using SportsData.Producer.Infrastructure.Data.Football.Entities;

namespace SportsData.Producer.Application.Seasons.Queries.GetCfpBracket;

public interface IGetCfpBracketQueryHandler
{
    Task<Result<CfpBracketDto>> ExecuteAsync(GetCfpBracketQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads a season's College Football Playoff games and hands them to
/// <see cref="CfpBracketBuilder"/>. A season without CFP games (any sport
/// but NCAA football, or before ESPN schedules them) returns an empty
/// bracket rather than NotFound, so callers can simply hide it.
/// </summary>
public class GetCfpBracketQueryHandler : IGetCfpBracketQueryHandler
{
    // Every real CFP team carries its seed (1-12) as its rank in the game;
    // ESPN's TBD placeholder carries 99.
    private const int MaxSeed = 12;

    private readonly TeamSportDataContext _dbContext;
    private readonly ILogoSelectionService _logoSelectionService;

    public GetCfpBracketQueryHandler(
        TeamSportDataContext dbContext,
        ILogoSelectionService logoSelectionService)
    {
        _dbContext = dbContext;
        _logoSelectionService = logoSelectionService;
    }

    public async Task<Result<CfpBracketDto>> ExecuteAsync(
        GetCfpBracketQuery query,
        CancellationToken cancellationToken = default)
    {
        var games = await _dbContext.Competitions
            .AsNoTracking()
            .Where(comp => comp.Contest.SeasonYear == query.SeasonYear
                           && comp.Contest.Sport == Sport.FootballNcaa
                           && comp.Contest.CancelledUtc == null)
            .Select(comp => new
            {
                CompetitionId = comp.Id,
                comp.ContestId,
                comp.Contest.StartDateUtc,
                comp.Contest.HomeScore,
                comp.Contest.AwayScore,
                comp.Contest.WinnerFranchiseSeasonId,
                IsFinal = comp.Contest.FinalizedUtc != null,
                // Newest event note, the same rule the matchup queries use.
                Headline = comp.Notes
                    .Where(n => n.Type == "event")
                    .OrderByDescending(n => n.CreatedUtc)
                    .Select(n => n.Headline)
                    .FirstOrDefault()
            })
            .Where(x => x.Headline != null && x.Headline.StartsWith("College Football Playoff"))
            .ToListAsync(cancellationToken);

        if (games.Count == 0)
            return new Success<CfpBracketDto>(new CfpBracketDto { SeasonYear = query.SeasonYear });

        var competitionIds = games.Select(g => g.CompetitionId).ToList();

        var competitors = await _dbContext.CompetitionCompetitors
            .AsNoTracking()
            .OfType<FootballCompetitionCompetitor>()
            .Where(c => competitionIds.Contains(c.CompetitionId)
                        && c.CuratedRankCurrent >= 1
                        && c.CuratedRankCurrent <= MaxSeed)
            .Select(c => new
            {
                c.CompetitionId,
                c.FranchiseSeasonId,
                c.HomeAway,
                Seed = c.CuratedRankCurrent!.Value
            })
            .ToListAsync(cancellationToken);

        var franchiseSeasonIds = competitors.Select(c => c.FranchiseSeasonId).Distinct().ToList();

        var teams = await _dbContext.FranchiseSeasons
            .AsNoTracking()
            .Where(fs => franchiseSeasonIds.Contains(fs.Id))
            .Select(fs => new
            {
                fs.Id,
                fs.FranchiseId,
                fs.Location,
                fs.Abbreviation,
                FranchiseSlug = fs.Franchise.Slug
            })
            .ToDictionaryAsync(fs => fs.Id, cancellationToken);

        var franchiseIds = teams.Values.Select(t => t.FranchiseId).Distinct().ToList();

        var franchiseLogos = (await _dbContext.FranchiseLogos
                .AsNoTracking()
                .Where(l => franchiseIds.Contains(l.FranchiseId))
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.FranchiseId)
            .ToDictionary(g => g.Key, g => (IEnumerable<ILogo>)g.ToList());

        var seasonLogos = (await _dbContext.FranchiseSeasonLogos
                .AsNoTracking()
                .Where(l => franchiseSeasonIds.Contains(l.FranchiseSeasonId))
                .ToListAsync(cancellationToken))
            .GroupBy(l => l.FranchiseSeasonId)
            .ToDictionary(g => g.Key, g => (IEnumerable<ILogo>)g.ToList());

        var competitorsByCompetition = competitors.ToLookup(c => c.CompetitionId);

        var cfpGames = games.Select(g => new CfpGame(
            g.ContestId,
            g.Headline!,
            g.StartDateUtc,
            g.IsFinal,
            competitorsByCompetition[g.CompetitionId]
                .Where(c => teams.ContainsKey(c.FranchiseSeasonId))
                .Select(c =>
                {
                    var team = teams[c.FranchiseSeasonId];
                    seasonLogos.TryGetValue(c.FranchiseSeasonId, out var fsLogos);
                    franchiseLogos.TryGetValue(team.FranchiseId, out var fLogos);

                    return new CfpBracketTeamDto
                    {
                        FranchiseSeasonId = c.FranchiseSeasonId,
                        Seed = c.Seed,
                        Name = team.Location,
                        Abbreviation = team.Abbreviation,
                        Slug = team.FranchiseSlug,
                        LogoUrlDark = _logoSelectionService.SelectWithFallback(fsLogos, fLogos, darkBackground: true)?.OriginalString,
                        LogoUrlLight = _logoSelectionService.SelectWithFallback(fsLogos, fLogos, darkBackground: false)?.OriginalString,
                        // Unplayed games carry 0-0, so a score only shows once final.
                        Score = !g.IsFinal
                            ? null
                            : string.Equals(c.HomeAway, "home", StringComparison.OrdinalIgnoreCase) ? g.HomeScore : g.AwayScore,
                        IsWinner = g.IsFinal && g.WinnerFranchiseSeasonId == c.FranchiseSeasonId
                    };
                })
                .ToList()));

        return new Success<CfpBracketDto>(CfpBracketBuilder.Build(query.SeasonYear, cfpGames));
    }
}
