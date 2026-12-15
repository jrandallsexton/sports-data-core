import { useEffect, useState } from "react";
import SeasonApi from "../api/seasonApi";

export function bracketHasGames(bracket) {
  return Boolean(
    bracket &&
      (bracket.firstRound?.length ||
        bracket.quarterfinals?.length ||
        bracket.semifinals?.length ||
        bracket.championship)
  );
}

/**
 * The College Football Playoff bracket for a season. Returns
 * { bracket, loading }; bracket stays null until the season has CFP games
 * (or when the request fails), so callers can simply not render.
 * Pass seasonYear = null to skip the request.
 */
export default function useCfpBracket(seasonYear, sport = "football", league = "ncaa") {
  const [bracket, setBracket] = useState(null);
  const [loading, setLoading] = useState(seasonYear != null);

  useEffect(() => {
    if (seasonYear == null) {
      setBracket(null);
      setLoading(false);
      return;
    }

    let cancelled = false;
    setLoading(true);

    SeasonApi.getCfpBracket(seasonYear, sport, league)
      .then((res) => {
        if (cancelled) return;
        const data = res?.data ?? res;
        setBracket(bracketHasGames(data) ? data : null);
      })
      .catch(() => {
        if (!cancelled) setBracket(null);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [seasonYear, sport, league]);

  return { bracket, loading };
}
