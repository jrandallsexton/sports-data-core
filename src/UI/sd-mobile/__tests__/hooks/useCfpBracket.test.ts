// The api client's transitive import chain pulls in firebase/auth; stub it
// (same rationale as RankingsCard.test.tsx).
jest.mock('firebase/auth', () => ({
  getAuth: () => ({ currentUser: null }),
}));

import { bracketRounds, currentRound } from '@/src/hooks/useCfpBracket';
import type { CfpBracket, CfpBracketGame } from '@/src/services/api/seasonApi';

const game = (id: string, isFinal = false): CfpBracketGame => ({
  contestId: id,
  startDateUtc: '2026-12-19T17:00:00Z',
  isFinal,
});

const bracket = (overrides: Partial<CfpBracket> = {}): CfpBracket => ({
  seasonYear: 2026,
  firstRound: [game('fr-1'), game('fr-2')],
  quarterfinals: [game('qf-1'), game('qf-2')],
  semifinals: [game('sf-1')],
  championship: game('ncg'),
  ...overrides,
});

describe('bracketRounds', () => {
  it('returns the rounds in order and leaves out empty ones', () => {
    const rounds = bracketRounds(bracket({ firstRound: [], quarterfinals: [] }));
    expect(rounds.map((r) => r.key)).toEqual(['semifinals', 'championship']);
  });

  it('is empty for no bracket or a bracket with no games', () => {
    expect(bracketRounds(null)).toEqual([]);
    expect(
      bracketRounds({ seasonYear: 2026, firstRound: [], quarterfinals: [], semifinals: [], championship: null })
    ).toEqual([]);
  });
});

describe('currentRound', () => {
  it('is the first round while any first-round game is unplayed', () => {
    const b = bracket({ firstRound: [game('fr-1', true), game('fr-2')] });
    expect(currentRound(b)?.key).toBe('firstRound');
  });

  it('moves on once every game in a round is final', () => {
    const b = bracket({ firstRound: [game('fr-1', true), game('fr-2', true)] });
    expect(currentRound(b)?.key).toBe('quarterfinals');
  });

  it('stays on the championship after it is final', () => {
    const b = bracket({
      firstRound: [game('fr-1', true)],
      quarterfinals: [game('qf-1', true)],
      semifinals: [game('sf-1', true)],
      championship: game('ncg', true),
    });
    expect(currentRound(b)?.key).toBe('championship');
  });

  it('is null without games', () => {
    expect(currentRound(undefined)).toBeNull();
  });
});
