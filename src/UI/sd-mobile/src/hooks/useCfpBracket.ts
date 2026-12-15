import { useQuery } from '@tanstack/react-query';
import {
  cfpBracketKeys,
  seasonApi,
  type CfpBracket,
  type CfpBracketGame,
} from '@/src/services/api/seasonApi';

export type CfpRoundKey = 'firstRound' | 'quarterfinals' | 'semifinals' | 'championship';

export interface CfpRound {
  key: CfpRoundKey;
  label: string;
  games: CfpBracketGame[];
}

/** The bracket's rounds in order, leaving out rounds with no games (the 4-team era has two). */
export function bracketRounds(bracket: CfpBracket | null | undefined): CfpRound[] {
  if (!bracket) return [];
  const rounds: CfpRound[] = [
    { key: 'firstRound', label: 'First Round', games: bracket.firstRound ?? [] },
    { key: 'quarterfinals', label: 'Quarterfinals', games: bracket.quarterfinals ?? [] },
    { key: 'semifinals', label: 'Semifinals', games: bracket.semifinals ?? [] },
    {
      key: 'championship',
      label: 'Championship',
      games: bracket.championship ? [bracket.championship] : [],
    },
  ];
  return rounds.filter((round) => round.games.length > 0);
}

/**
 * The round to feature right now: the first one with a game still to be
 * played, or the last round once everything is final (the champion stays
 * on show until the season rolls over).
 */
export function currentRound(bracket: CfpBracket | null | undefined): CfpRound | null {
  const rounds = bracketRounds(bracket);
  return rounds.find((round) => round.games.some((g) => !g.isFinal)) ?? rounds[rounds.length - 1] ?? null;
}

/**
 * The College Football Playoff bracket for a season. `bracket` stays null
 * until the season has CFP games (and on error), so callers just don't
 * render. Pass seasonYear = null to skip the request.
 */
export function useCfpBracket(seasonYear: number | null, sport = 'football', league = 'ncaa') {
  const enabled = seasonYear !== null && sport === 'football' && league === 'ncaa';

  const { data, isLoading } = useQuery({
    queryKey: cfpBracketKeys.season(sport, league, seasonYear ?? 0),
    queryFn: async () => (await seasonApi.getCfpBracket(seasonYear!, sport, league)).data,
    enabled,
    // Results change a few times per game day; 5 minutes keeps the home
    // screen from refetching on every focus without going stale for long.
    staleTime: 5 * 60 * 1000,
  });

  const bracket = bracketRounds(data).length > 0 ? (data ?? null) : null;
  return { bracket, loading: enabled && isLoading };
}
