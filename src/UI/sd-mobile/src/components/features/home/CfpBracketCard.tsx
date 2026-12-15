import React from 'react';
import { View, StyleSheet, TouchableOpacity } from 'react-native';
import { useRouter } from 'expo-router';

import { Text } from '@/src/components/ui/AppText';
import { useColorScheme } from '@/src/lib/theme/ThemeContext';
import { getTheme } from '@/constants/Colors';
import { useCurrentSeasonYear } from '@/src/hooks/useCurrentSeasonYear';
import { useCfpBracket, currentRound } from '@/src/hooks/useCfpBracket';
import { useUserTimeZone } from '@/src/hooks/useUserTimeZone';
import { formatToUserTime } from '@/src/utils/timeUtils';
import { teamRoute } from '@/src/utils/sportLinks';
import type { CfpBracketTeam } from '@/src/services/api/seasonApi';
import { CfpGameCard } from '@/src/components/features/cfp/CfpGameCard';

/**
 * Tier 2 home card — the College Football Playoff round in progress (the
 * first round with a game still to play, or the title game once it's
 * final), in kickoff order, linking to the full bracket on the rankings
 * screen. Web sibling
 * of sd-ui's CfpBracketCard, which draws the whole bracket; mobile shows
 * one round (operator call 2026-12-15: home real estate is tighter here,
 * same reasoning as RankingsCard's top 5).
 *
 * Renders nothing while loading, on error, and whenever the current NCAA
 * season has no CFP games, so it only appears in the playoff window.
 */
export function CfpBracketCard() {
  const scheme = useColorScheme();
  const theme = getTheme(scheme);
  const router = useRouter();
  const userTz = useUserTimeZone();
  const { seasonYear } = useCurrentSeasonYear();
  const { bracket } = useCfpBracket(seasonYear);

  const round = currentRound(bracket);
  if (!round || seasonYear === null) return null;

  // Kickoff order, not bracket order: this card answers "what's on next".
  // The full bracket keeps bracket order.
  const games = [...round.games].sort(
    (a, b) => new Date(a.startDateUtc).getTime() - new Date(b.startDateUtc).getTime()
  );

  const openBracket = () => {
    router.push('/sport/football/ncaa/rankings' as never);
  };

  const openTeam = (team: CfpBracketTeam) => {
    router.push(
      teamRoute({ sport: 'football', league: 'ncaa', slug: team.slug, seasonYear }) as never
    );
  };

  return (
    <View style={[styles.card, { backgroundColor: theme.card, borderColor: theme.border }]}>
      <View style={styles.headerRow}>
        <Text style={[styles.eyebrow, { color: theme.tint }]} numberOfLines={1}>
          {`CFP · ${round.label.toUpperCase()}`}
        </Text>
        <TouchableOpacity
          onPress={openBracket}
          hitSlop={8}
          accessibilityRole="button"
          accessibilityLabel="Open full playoff bracket"
        >
          <Text style={[styles.full, { color: theme.tint }]}>Full bracket ›</Text>
        </TouchableOpacity>
      </View>

      <View style={styles.games}>
        {games.map((game) => {
          const label =
            game.bowlName ?? (round.key === 'championship' ? 'National Championship' : null);
          // Final games show the result in the rows; the kickoff time only
          // matters before then.
          const when = game.isFinal ? 'Final' : formatToUserTime(game.startDateUtc, userTz);
          return (
            <CfpGameCard
              key={game.contestId}
              game={game}
              meta={[label, when].filter(Boolean).join(' · ')}
              theme={theme}
              scheme={scheme}
              onTeamPress={openTeam}
            />
          );
        })}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  // Card recipe matches RankingsCard / JoinableLeaguesCard exactly.
  card: {
    borderRadius: 14,
    borderWidth: StyleSheet.hairlineWidth,
    padding: 16,
  },
  headerRow: {
    flexDirection: 'row',
    alignItems: 'baseline',
    justifyContent: 'space-between',
    gap: 8,
    marginBottom: 8,
  },
  eyebrow: {
    flexShrink: 1,
    fontSize: 11,
    fontWeight: '700',
    letterSpacing: 1.5,
  },
  full: {
    fontSize: 13,
    fontWeight: '700',
  },
  games: {
    gap: 8,
  },
});
