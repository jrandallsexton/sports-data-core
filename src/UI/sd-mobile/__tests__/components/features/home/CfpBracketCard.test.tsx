import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react-native';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

// The api client's transitive import chain pulls in firebase/auth; stub it
// (same rationale as RankingsCard.test.tsx).
jest.mock('firebase/auth', () => ({
  getAuth: () => ({ currentUser: null }),
}));

jest.mock('@/src/services/api/seasonApi', () => {
  const actual = jest.requireActual('@/src/services/api/seasonApi');
  return {
    ...actual,
    seasonApi: {
      getCurrentSeason: jest.fn(),
      getCfpBracket: jest.fn(),
    },
  };
});

jest.mock('@/src/hooks/useUserTimeZone', () => ({
  useUserTimeZone: () => 'America/New_York',
}));

const mockPush = jest.fn();
jest.mock('expo-router', () => ({
  useRouter: () => ({ push: mockPush }),
}));

import { CfpBracketCard } from '@/src/components/features/home/CfpBracketCard';
import { seasonApi, cfpBracketKeys } from '@/src/services/api/seasonApi';

function renderWithProviders(ui: React.ReactElement) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  return {
    client,
    ...render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>),
  };
}

// The card renders nothing while loading too, so an absence check is only
// meaningful once the bracket query has settled (success or error).
async function waitForBracketQueryToSettle(client: QueryClient) {
  await waitFor(() => {
    // Exact 2026 key: before the season year loads, the hook registers a
    // disabled query that stays pending forever.
    const query = client.getQueryCache().find({
      queryKey: cfpBracketKeys.season('football', 'ncaa', 2026),
      exact: true,
    });
    expect(query?.state.status).toMatch(/^(success|error)$/);
  });
}

const team = (seed: number, name: string, extra: Record<string, unknown> = {}) => ({
  franchiseSeasonId: `fs-${seed}`,
  seed,
  name,
  abbreviation: name.slice(0, 4).toUpperCase(),
  slug: name.toLowerCase().replace(/\s+/g, '-'),
  score: null,
  isWinner: false,
  ...extra,
});

const emptyBracket = {
  seasonYear: 2026,
  firstRound: [],
  quarterfinals: [],
  semifinals: [],
  championship: null,
};

// 2026 as of 2026-12-15: first round set (Friday night kickoff = Sat 01:00 UTC),
// quarterfinal hosts known, later rounds TBD.
const bracket2026 = {
  ...emptyBracket,
  firstRound: [
    {
      contestId: 'fr-1',
      startDateUtc: '2026-12-19T01:00:00Z',
      isFinal: false,
      team1: team(8, 'BYU'),
      team2: team(9, 'Indiana'),
    },
    {
      contestId: 'fr-2',
      startDateUtc: '2026-12-19T20:30:00Z',
      isFinal: false,
      team1: team(5, 'Texas'),
      team2: team(12, 'Boise State'),
    },
  ],
  quarterfinals: [
    {
      contestId: 'qf-1',
      bowlName: 'Chick-fil-A Peach Bowl',
      startDateUtc: '2027-01-01T21:00:00Z',
      isFinal: false,
      team1: team(1, 'Georgia'),
      team2Source: 'Winner 8/9',
    },
  ],
  semifinals: [],
  championship: { contestId: 'ncg', startDateUtc: '2027-01-26T00:30:00Z', isFinal: false },
};

beforeEach(() => {
  jest.clearAllMocks();
  (seasonApi.getCurrentSeason as jest.Mock).mockResolvedValue({ data: { seasonYear: 2026 } });
});

describe('CfpBracketCard', () => {
  it('shows the round in progress with seeds and kickoff times', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockResolvedValue({ data: bracket2026 });

    renderWithProviders(<CfpBracketCard />);

    expect(await screen.findByText('CFP · FIRST ROUND')).toBeTruthy();
    expect(screen.getByText('BYU')).toBeTruthy();
    expect(screen.getByText('Boise State')).toBeTruthy();
    expect(screen.getByText('12')).toBeTruthy();
    // Friday night ET, so the weekday shows; Saturday games omit it.
    expect(screen.getByText('Dec 18 (Fri) @ 8:00 PM')).toBeTruthy();
    expect(screen.getByText('Dec 19 @ 3:30 PM')).toBeTruthy();
    // Later rounds stay on the full bracket.
    expect(screen.queryByText('Georgia')).toBeNull();
    expect(seasonApi.getCfpBracket).toHaveBeenCalledWith(2026, 'football', 'ncaa');
  });

  it('lists the round in kickoff order, not bracket order', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockResolvedValue({
      data: { ...bracket2026, firstRound: [...bracket2026.firstRound].reverse() },
    });

    renderWithProviders(<CfpBracketCard />);

    await screen.findByText('CFP · FIRST ROUND');
    const times = screen.getAllByText(/@/).map((node) => node.props.children);
    expect(times).toEqual(['Dec 18 (Fri) @ 8:00 PM', 'Dec 19 @ 3:30 PM']);
  });

  it('moves to the quarterfinals once the first round is final and shows results there', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockResolvedValue({
      data: {
        ...bracket2026,
        firstRound: bracket2026.firstRound.map((g) => ({ ...g, isFinal: true })),
      },
    });

    renderWithProviders(<CfpBracketCard />);

    expect(await screen.findByText('CFP · QUARTERFINALS')).toBeTruthy();
    expect(screen.getByText('Georgia')).toBeTruthy();
    expect(screen.getByText('Winner 8/9')).toBeTruthy();
    expect(screen.getByText(/Chick-fil-A Peach Bowl · /)).toBeTruthy();
  });

  it('links to the full bracket and to team screens', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockResolvedValue({ data: bracket2026 });

    renderWithProviders(<CfpBracketCard />);

    fireEvent.press(await screen.findByLabelText('Open full playoff bracket'));
    expect(mockPush).toHaveBeenCalledWith('/sport/football/ncaa/rankings');

    fireEvent.press(screen.getByLabelText('Open Indiana, seed 9'));
    expect(mockPush).toHaveBeenLastCalledWith({
      pathname: '/sport/[sport]/[league]/team/[slug]',
      params: { sport: 'football', league: 'ncaa', slug: 'indiana', season: '2026' },
    });
  });

  it('renders nothing when the season has no CFP games', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockResolvedValue({ data: emptyBracket });

    const { client } = renderWithProviders(<CfpBracketCard />);

    await waitForBracketQueryToSettle(client);
    expect(seasonApi.getCfpBracket).toHaveBeenCalled();
    expect(screen.queryByText(/CFP ·/)).toBeNull();
  });

  it('renders nothing when the request fails', async () => {
    (seasonApi.getCfpBracket as jest.Mock).mockRejectedValue(new Error('boom'));

    const { client } = renderWithProviders(<CfpBracketCard />);

    await waitForBracketQueryToSettle(client);
    expect(seasonApi.getCfpBracket).toHaveBeenCalled();
    expect(screen.queryByText(/CFP ·/)).toBeNull();
  });
});
