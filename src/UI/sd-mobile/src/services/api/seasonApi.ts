import { apiClient } from './client';

// Matches SportsData.Core.Dtos.Canonical.SeasonPhaseDto.
// TypeCode: 1 = Preseason, 2 = Regular Season, 3 = Postseason, 4 = Off Season.
export interface SeasonPhase {
  typeCode: number;
  name: string;
  startDate: string;
  endDate: string;
}

// Matches SportsData.Core.Dtos.Canonical.CurrentSeasonDto.
export interface CurrentSeason {
  seasonYear: number;
  name: string;
  startDate: string;
  endDate: string;
  phases: SeasonPhase[];
}

export const REGULAR_SEASON_TYPE_CODE = 2;

// Matches SportsData.Core.Dtos.Canonical.CfpBracketTeamDto.
export interface CfpBracketTeam {
  franchiseSeasonId: string;
  seed: number;
  name: string;
  abbreviation: string;
  slug: string;
  logoUrlDark?: string | null;
  logoUrlLight?: string | null;
  // The server sends null until the game is final, so scheduled games never
  // show 0-0 (the stored scores for unplayed games are 0-0; the Producer
  // nulls them).
  score?: number | null;
  isWinner: boolean;
}

// Matches SportsData.Core.Dtos.Canonical.CfpBracketGameDto. team1 is the top
// slot in bracket order; a null team is TBD, labelled by its source
// ("Winner 8/9") when the server knows it.
export interface CfpBracketGame {
  contestId: string;
  bowlName?: string | null;
  startDateUtc: string;
  isFinal: boolean;
  team1?: CfpBracketTeam | null;
  team2?: CfpBracketTeam | null;
  team1Source?: string | null;
  team2Source?: string | null;
}

// Matches SportsData.Core.Dtos.Canonical.CfpBracketDto. Each round's games
// are already in bracket order; empty rounds and a null championship mean
// the season has no CFP games (yet).
export interface CfpBracket {
  seasonYear: number;
  firstRound: CfpBracketGame[];
  quarterfinals: CfpBracketGame[];
  semifinals: CfpBracketGame[];
  championship?: CfpBracketGame | null;
}

export const cfpBracketKeys = {
  season: (sport: string, league: string, seasonYear: number) =>
    ['season', 'cfp-bracket', sport, league, seasonYear] as const,
};

/**
 * Canonical react-query keys for current-season lookups. Every consumer
 * MUST use these — the off-season countdown and useCurrentSeasonYear
 * once used different ad-hoc keys for the same endpoint, so react-query
 * couldn't dedupe and the home screen fetched NCAA's season twice.
 */
export const currentSeasonKeys = {
  current: (sport: string, league: string) =>
    ['season', 'current', sport, league] as const,
};

/**
 * Retry policy for current-season observers (use on EVERY observer of a
 * currentSeasonKeys query — mixed policies on one key are confusing).
 * 404 is the VALID "no season sourced" state — never retry it. Anything
 * else (timeouts, connection failures, 5xx) gets the bounded retry a
 * blank seasonYear deserves, since a resolved failure disables
 * dependent queries (rankings) until the next mount.
 */
export const currentSeasonRetry = (failureCount: number, error: unknown): boolean => {
  const status = (error as { response?: { status?: number } })?.response?.status;
  if (status === 404) return false;
  return failureCount < 2;
};

export const seasonApi = {
  // GET /api/{sport}/{league}/seasons/current — current-or-upcoming season with
  // its phases. Raw phase data; the caller interprets it (e.g. the off-season
  // countdown reads the Regular Season phase's startDate). `sport`/`league` are
  // route segments, e.g. ('football','ncaa').
  getCurrentSeason: (sport: string, league: string) =>
    apiClient.get<CurrentSeason>(`/api/${sport}/${league}/seasons/current`),

  // GET /ui/season/{seasonYear}/cfp-bracket — the College Football Playoff
  // bracket built server-side from the season's CFP games. Other sports get
  // an empty bracket.
  getCfpBracket: (seasonYear: number, sport = 'football', league = 'ncaa') =>
    apiClient.get<CfpBracket>(
      `/ui/season/${seasonYear}/cfp-bracket?sport=${sport}&league=${league}`
    ),
};
