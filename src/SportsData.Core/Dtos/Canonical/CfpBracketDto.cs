using System;
using System.Collections.Generic;

namespace SportsData.Core.Dtos.Canonical;

/// <summary>
/// The College Football Playoff bracket for one season, built from the
/// season's CFP games. Games in each round are in bracket order (top to
/// bottom), so a UI can draw them without re-deriving the pairings. Empty
/// lists and a null <see cref="Championship"/> mean the season has no CFP
/// games (yet).
/// </summary>
public record CfpBracketDto
{
    public int SeasonYear { get; init; }

    public List<CfpBracketGameDto> FirstRound { get; init; } = [];

    public List<CfpBracketGameDto> Quarterfinals { get; init; } = [];

    public List<CfpBracketGameDto> Semifinals { get; init; } = [];

    public CfpBracketGameDto? Championship { get; init; }
}

public record CfpBracketGameDto
{
    public Guid ContestId { get; init; }

    /// <summary>The bowl hosting the game ("Vrbo Fiesta Bowl"); null for first-round and title games.</summary>
    public string? BowlName { get; init; }

    public DateTime StartDateUtc { get; init; }

    public bool IsFinal { get; init; }

    /// <summary>
    /// The team in the top slot of this game in bracket order (the better
    /// seed in the first round and quarterfinals). Null while TBD.
    /// </summary>
    public CfpBracketTeamDto? Team1 { get; init; }

    /// <summary>The team in the bottom slot. Null while TBD.</summary>
    public CfpBracketTeamDto? Team2 { get; init; }

    /// <summary>Where a TBD <see cref="Team1"/> comes from ("Winner 8/9"); null when unknown.</summary>
    public string? Team1Source { get; init; }

    /// <summary>Where a TBD <see cref="Team2"/> comes from ("Winner 8/9"); null when unknown.</summary>
    public string? Team2Source { get; init; }
}

public record CfpBracketTeamDto
{
    public Guid FranchiseSeasonId { get; init; }

    public int Seed { get; init; }

    /// <summary>Short school name ("BYU").</summary>
    public string Name { get; init; } = string.Empty;

    public string Abbreviation { get; init; } = string.Empty;

    public string Slug { get; init; } = string.Empty;

    public string? LogoUrlDark { get; init; }

    public string? LogoUrlLight { get; init; }

    public int? Score { get; init; }

    public bool IsWinner { get; init; }
}
