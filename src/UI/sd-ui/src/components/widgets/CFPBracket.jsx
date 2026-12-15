import React from "react";
import { Link } from "react-router-dom";
import { useTheme } from "../../contexts/ThemeContext";
import { teamLink } from "../../utils/sportLinks";
import "./CFPBracket.css";

/**
 * College Football Playoff bracket, drawn from the server-built bracket
 * (GET /ui/season/{seasonYear}/cfp-bracket). Games arrive in bracket order
 * per round, so this component only lays them out: each round is a column
 * whose games are spaced evenly, which centres every game between the two
 * games that feed it.
 *
 * bracket: {
 *   firstRound: [game], quarterfinals: [game], semifinals: [game],
 *   championship: game | null
 * }
 * game: { contestId, bowlName, startDateUtc, isFinal,
 *         team1, team2, team1Source, team2Source }
 * team: { franchiseSeasonId, seed, name, slug, logoUrlDark, logoUrlLight,
 *         score, isWinner }
 *
 * Rounds with no games (the 4-team era has no first round or
 * quarterfinals) are left out.
 */
function CFPBracket({ bracket, seasonYear }) {
  const { theme } = useTheme();

  if (!bracket) return null;

  const rounds = [
    { key: "first-round", label: "First Round", games: bracket.firstRound || [] },
    { key: "quarterfinals", label: "Quarterfinals", games: bracket.quarterfinals || [] },
    { key: "semifinals", label: "Semifinals", games: bracket.semifinals || [] },
    {
      key: "championship",
      label: "Championship",
      games: bracket.championship ? [bracket.championship] : [],
    },
  ].filter((round) => round.games.length > 0);

  if (rounds.length === 0) return null;

  return (
    <div
      className="cfp-bracket"
      style={{ "--cfp-round-count": rounds.length }}
      aria-label="College Football Playoff bracket"
    >
      {rounds.map((round) => (
        <section key={round.key} className={`cfp-bracket__round cfp-bracket__round--${round.key}`}>
          <h4 className="cfp-bracket__round-label">{round.label}</h4>
          <div className="cfp-bracket__games">
            {round.games.map((game, index) => (
              <BracketGame
                key={game.contestId || `${round.key}-${index}`}
                game={game}
                label={game.bowlName || (round.key === "championship" ? "National Championship" : null)}
                seasonYear={seasonYear}
                theme={theme}
              />
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}

function BracketGame({ game, label, seasonYear, theme }) {
  const date = formatDate(game.startDateUtc);
  const meta = [label, date].filter(Boolean).join(" · ");

  return (
    <div className={`cfp-game${game.isFinal ? " cfp-game--final" : ""}`}>
      <BracketTeam team={game.team1} source={game.team1Source} isFinal={game.isFinal} seasonYear={seasonYear} theme={theme} />
      <BracketTeam team={game.team2} source={game.team2Source} isFinal={game.isFinal} seasonYear={seasonYear} theme={theme} />
      {meta && <div className="cfp-game__meta">{meta}</div>}
    </div>
  );
}

function BracketTeam({ team, source, isFinal, seasonYear, theme }) {
  if (!team) {
    return (
      <div className="cfp-team cfp-team--tbd">
        <span className="cfp-team__seed" />
        <span className="cfp-team__name">{source || "TBD"}</span>
      </div>
    );
  }

  const logoSrc =
    theme === "dark"
      ? team.logoUrlDark || team.logoUrlLight
      : team.logoUrlLight || team.logoUrlDark;

  const outcome = isFinal ? (team.isWinner ? " cfp-team--winner" : " cfp-team--loser") : "";

  return (
    <div className={`cfp-team${outcome}`} data-testid={`cfp-team-${team.franchiseSeasonId}`}>
      <span className="cfp-team__seed">{team.seed}</span>
      <span className="cfp-team__logo" aria-hidden="true">
        {logoSrc ? <img src={logoSrc} alt="" /> : null}
      </span>
      {team.slug ? (
        <Link to={teamLink(team.slug, seasonYear)} className="cfp-team__name">
          {team.name}
        </Link>
      ) : (
        <span className="cfp-team__name">{team.name}</span>
      )}
      {team.score != null && <span className="cfp-team__score">{team.score}</span>}
    </div>
  );
}

function formatDate(value) {
  if (!value) return null;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return null;
  return date.toLocaleDateString(undefined, { month: "short", day: "numeric" });
}

export default CFPBracket;
