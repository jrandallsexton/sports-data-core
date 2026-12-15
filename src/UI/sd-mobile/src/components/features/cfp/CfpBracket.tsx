import React from 'react';
import { View, StyleSheet, ScrollView } from 'react-native';
import { useRouter } from 'expo-router';

import { Text } from '@/src/components/ui/AppText';
import { useColorScheme } from '@/src/lib/theme/ThemeContext';
import { getTheme } from '@/constants/Colors';
import { bracketRounds } from '@/src/hooks/useCfpBracket';
import { useUserTimeZone } from '@/src/hooks/useUserTimeZone';
import { formatToMonthDay } from '@/src/utils/timeUtils';
import { teamRoute } from '@/src/utils/sportLinks';
import type { CfpBracket as CfpBracketData, CfpBracketTeam } from '@/src/services/api/seasonApi';
import { CfpGameCard } from './CfpGameCard';

// Column geometry. Every column gets the height of the tallest round and
// spaces its games evenly, which centres each game between the two that
// feed it (4 -> 4 -> 2 -> 1), the same rule as sd-ui's CFPBracket.
const COLUMN_WIDTH = 176;
const COLUMN_GAP = 12;
const GAME_HEIGHT = 84;
const GAME_GAP = 10;

interface CfpBracketProps {
  bracket: CfpBracketData;
  seasonYear: number;
}

/**
 * The full College Football Playoff bracket, one column per round. A phone
 * fits about two columns, so the bracket scrolls sideways and snaps a round
 * at a time. Mobile twin of sd-ui's CFPBracket (which lays all four columns
 * out at once on desktop).
 */
export function CfpBracket({ bracket, seasonYear }: CfpBracketProps) {
  const scheme = useColorScheme();
  const theme = getTheme(scheme);
  const router = useRouter();
  const userTz = useUserTimeZone();

  const rounds = bracketRounds(bracket);
  if (rounds.length === 0) return null;

  const mostGames = Math.max(...rounds.map((r) => r.games.length));
  const columnHeight = mostGames * GAME_HEIGHT + (mostGames - 1) * GAME_GAP;

  const openTeam = (team: CfpBracketTeam) => {
    router.push(
      teamRoute({ sport: 'football', league: 'ncaa', slug: team.slug, seasonYear }) as never
    );
  };

  return (
    <ScrollView
      horizontal
      showsHorizontalScrollIndicator={false}
      snapToInterval={COLUMN_WIDTH + COLUMN_GAP}
      decelerationRate="fast"
      contentContainerStyle={styles.content}
      accessibilityLabel="College Football Playoff bracket"
    >
      {rounds.map((round) => (
        <View key={round.key} style={styles.column}>
          <Text style={[styles.roundLabel, { color: theme.tint }]}>
            {round.label.toUpperCase()}
          </Text>
          <View style={[styles.games, { height: columnHeight }]}>
            {round.games.map((game) => {
              const label =
                game.bowlName ?? (round.key === 'championship' ? 'National Championship' : null);
              const date = formatToMonthDay(game.startDateUtc, userTz);
              return (
                <CfpGameCard
                  key={game.contestId}
                  game={game}
                  meta={[label, date].filter(Boolean).join(' · ')}
                  theme={theme}
                  scheme={scheme}
                  onTeamPress={openTeam}
                />
              );
            })}
          </View>
        </View>
      ))}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: {
    gap: COLUMN_GAP,
    paddingRight: COLUMN_GAP,
  },
  column: {
    width: COLUMN_WIDTH,
  },
  roundLabel: {
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 1,
    textAlign: 'center',
    marginBottom: 6,
  },
  games: {
    justifyContent: 'space-around',
  },
});
