import React from 'react';
import { View, StyleSheet, TouchableOpacity, Image } from 'react-native';

import { Text } from '@/src/components/ui/AppText';
import type { ColorScheme, Palette } from '@/constants/Colors';
import type { CfpBracketGame, CfpBracketTeam } from '@/src/services/api/seasonApi';

interface CfpGameCardProps {
  game: CfpBracketGame;
  /** Bowl / round and date line under the teams. */
  meta: string | null;
  theme: Palette;
  scheme: ColorScheme;
  onTeamPress: (team: CfpBracketTeam) => void;
}

/**
 * One CFP game: two team rows (seed, logo, name, final score) and a meta
 * line. Shared by the full bracket and the home card's current-round list.
 * After a final, the winner's row is bold and the loser's dimmed. A TBD
 * slot shows where its team comes from ("Winner 8/9") when known.
 */
export function CfpGameCard({ game, meta, theme, scheme, onTeamPress }: CfpGameCardProps) {
  return (
    <View
      style={[styles.game, { backgroundColor: theme.backgroundSecondary, borderColor: theme.border }]}
    >
      <TeamRow
        team={game.team1}
        source={game.team1Source}
        isFinal={game.isFinal}
        theme={theme}
        scheme={scheme}
        onPress={onTeamPress}
      />
      <TeamRow
        team={game.team2}
        source={game.team2Source}
        isFinal={game.isFinal}
        theme={theme}
        scheme={scheme}
        onPress={onTeamPress}
      />
      {meta ? (
        <Text style={[styles.meta, { color: theme.textSecondary }]} numberOfLines={1}>
          {meta}
        </Text>
      ) : null}
    </View>
  );
}

interface TeamRowProps {
  team?: CfpBracketTeam | null;
  source?: string | null;
  isFinal: boolean;
  theme: Palette;
  scheme: ColorScheme;
  onPress: (team: CfpBracketTeam) => void;
}

function TeamRow({ team, source, isFinal, theme, scheme, onPress }: TeamRowProps) {
  if (!team) {
    return (
      <View style={[styles.team, { backgroundColor: theme.card }]}>
        <Text style={styles.seed} />
        <Text style={[styles.tbd, { color: theme.textMuted }]} numberOfLines={1}>
          {source || 'TBD'}
        </Text>
      </View>
    );
  }

  const logo =
    scheme === 'dark' ? team.logoUrlDark || team.logoUrlLight : team.logoUrlLight || team.logoUrlDark;
  const won = isFinal && team.isWinner;
  const lost = isFinal && !team.isWinner;

  return (
    <TouchableOpacity
      onPress={() => onPress(team)}
      activeOpacity={0.6}
      accessibilityRole="button"
      accessibilityLabel={
        `Open ${team.name}, seed ${team.seed}` +
        (team.score != null ? `, ${team.score} points${won ? ', won' : ', lost'}` : '')
      }
      testID={`cfp-team-${team.franchiseSeasonId}`}
      style={[styles.team, { backgroundColor: theme.card }, lost && styles.lost]}
    >
      <Text style={[styles.seed, { color: theme.tint }]}>{team.seed}</Text>
      {/* Slot always renders so logo-less rows keep column alignment. */}
      <View style={styles.logoSlot}>
        {logo ? <Image source={{ uri: logo }} style={styles.logo} /> : null}
      </View>
      <Text
        style={[styles.name, { color: theme.text }, won && styles.bold]}
        numberOfLines={1}
      >
        {team.name}
      </Text>
      {team.score != null ? (
        <Text style={[styles.score, { color: theme.text }, won && styles.bold]}>{team.score}</Text>
      ) : null}
    </TouchableOpacity>
  );
}

const styles = StyleSheet.create({
  game: {
    borderRadius: 8,
    borderWidth: StyleSheet.hairlineWidth,
    padding: 3,
    gap: 2,
  },
  team: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 6,
    minHeight: 30,
    paddingHorizontal: 6,
    borderRadius: 5,
  },
  lost: {
    opacity: 0.5,
  },
  seed: {
    minWidth: 16,
    textAlign: 'right',
    fontSize: 12,
    fontWeight: '700',
    fontVariant: ['tabular-nums'],
  },
  logoSlot: {
    width: 18,
    alignItems: 'center',
  },
  logo: {
    width: 18,
    height: 18,
    resizeMode: 'contain',
  },
  name: {
    flex: 1,
    fontSize: 13,
    fontWeight: '500',
  },
  tbd: {
    flex: 1,
    fontSize: 12,
    fontStyle: 'italic',
  },
  score: {
    fontSize: 13,
    fontWeight: '600',
    fontVariant: ['tabular-nums'],
  },
  bold: {
    fontWeight: '700',
  },
  meta: {
    fontSize: 11,
    textAlign: 'center',
    paddingTop: 2,
    paddingHorizontal: 4,
  },
});
