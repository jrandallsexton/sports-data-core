import { Link } from "react-router-dom";
import useCurrentSeasonYear from "../../hooks/useCurrentSeasonYear";
import useCfpBracket from "../../hooks/useCfpBracket";
import CFPBracket from "../widgets/CFPBracket";
import { rankingsLink } from "../../utils/sportLinks";
import "./CfpBracketCard.css";

/**
 * Tier 2 — the College Football Playoff bracket for the current NCAA
 * season, from the first CFP game ESPN schedules through the title game.
 * Renders null while loading, on error, and whenever the season has no CFP
 * games, so the home page only shows it during the playoff window.
 */
function CfpBracketCard() {
  const { seasonYear, loading: seasonLoading } = useCurrentSeasonYear();
  const { bracket } = useCfpBracket(seasonLoading ? null : seasonYear);

  if (!bracket) return null;

  return (
    <div className="cfp-bracket-card">
      <div className="cfp-bracket-card__header">
        <div className="cfp-bracket-card__eyebrow">COLLEGE FOOTBALL PLAYOFF</div>
        <Link to={rankingsLink(seasonYear)} className="cfp-bracket-card__full">
          CFP rankings ›
        </Link>
      </div>
      <CFPBracket bracket={bracket} seasonYear={seasonYear} />
    </div>
  );
}

export default CfpBracketCard;
