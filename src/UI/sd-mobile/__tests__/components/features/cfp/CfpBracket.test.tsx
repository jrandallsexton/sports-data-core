import React from 'react';
import { render, screen } from '@testing-library/react-native';

// The api client's transitive import chain pulls in firebase/auth; stub it
// (same rationale as RankingsCard.test.tsx).
jest.mock('firebase/auth', () => ({
  getAuth: () => ({ currentUser: null }),
}));

jest.mock('@/src/hooks/useUserTimeZone', () => ({
  useUserTimeZone: () => 'America/New_York',
}));

jest.mock('expo-router', () => ({
  useRouter: () => ({ push: jest.fn() }),
}));

import { CfpBracket } from '@/src/components/features/cfp/CfpBracket';
import type { CfpBracket as CfpBracketData } from '@/src/services/api/seasonApi';

const team = (seed: number, name: string, score: number, isWinner = false) => ({
  franchiseSeasonId: `fs-${name}`,
  seed,
  name,
  abbreviation: name.slice(0, 4).toUpperCase(),
  slug: name.toLowerCase(),
  score,
  isWinner,
});

describe('CfpBracket', () => {
  it('draws each round with bowls, dates, scores and the winner', () => {
    const bracket: CfpBracketData = {
      seasonYear: 2025,
      firstRound: [],
      quarterfinals: [],
      semifinals: [
        {
          contestId: 'sf-1',
          bowlName: 'Chick-fil-A Peach Bowl',
          startDateUtc: '2026-01-10T00:30:00Z',
          isFinal: true,
          team1: team(1, 'Indiana', 56, true),
          team2: team(5, 'Oregon', 22),
        },
      ],
      championship: {
        contestId: 'ncg',
        startDateUtc: '2026-01-20T00:30:00Z',
        isFinal: true,
        team1: team(1, 'Indiana', 27, true),
        team2: team(10, 'Miami', 21),
      },
    };

    render(<CfpBracket bracket={bracket} seasonYear={2025} />);

    // The 4-team-style input has no first round or quarterfinals: no empty columns.
    expect(screen.queryByText('FIRST ROUND')).toBeNull();
    expect(screen.getByText('SEMIFINALS')).toBeTruthy();
    expect(screen.getByText('CHAMPIONSHIP')).toBeTruthy();

    expect(screen.getByText('Chick-fil-A Peach Bowl · 1/9')).toBeTruthy();
    expect(screen.getByText('National Championship · 1/19')).toBeTruthy();
    expect(screen.getByText('56')).toBeTruthy();
    expect(screen.getByLabelText('Open Indiana, seed 1, 27 points, won')).toBeTruthy();
    expect(screen.getByLabelText('Open Miami, seed 10, 21 points, lost')).toBeTruthy();
  });

  it('renders nothing for a bracket with no games', () => {
    const { toJSON } = render(
      <CfpBracket
        bracket={{ seasonYear: 2026, firstRound: [], quarterfinals: [], semifinals: [], championship: null }}
        seasonYear={2026}
      />
    );
    expect(toJSON()).toBeNull();
  });
});
