import apiClient from "./apiClient";

// Session-lifetime promise cache for the current-season lookup. The
// answer changes roughly once a YEAR, yet multiple independent surfaces
// need it (off-season countdown fetches both sports, rankings resolve
// their season year) — without a cache the home page fired the same
// NCAA request twice per load. Caching the PROMISE (not the result)
// also dedupes concurrent first-load calls. A failed request is evicted
// so the next caller retries instead of caching an error forever.
const currentSeasonCache = new Map();
// Fresh for an hour (matches mobile's staleTime): long enough to kill
// the duplicate-call problem, short enough that a tab left open across
// a season rollover picks up the new season without a reload.
const CURRENT_SEASON_TTL_MS = 60 * 60 * 1000;

const SeasonApi = {
  getSeasonOverview: (seasonYear) =>
    apiClient.get(`/ui/season/${seasonYear}/overview`),

  // College Football Playoff bracket for a season, built server-side from
  // the season's CFP games (seeds, bowls, scores, winners). Other sports
  // get an empty bracket.
  getCfpBracket: (seasonYear, sport = "football", league = "ncaa") =>
    apiClient.get(`/ui/season/${seasonYear}/cfp-bracket`, {
      params: { sport, league },
    }),

  // Current-or-upcoming season for a sport, with its phases. Standard endpoint
  // returning raw phase data (TypeCode + dates); the caller interprets it —
  // e.g. the off-season countdown reads the Regular Season (TypeCode 2) phase's
  // startDate. `sport`/`league` are the route segments, e.g. ("football","ncaa").
  getCurrentSeason: (sport, league) => {
    const key = `${sport}/${league}`;
    const cached = currentSeasonCache.get(key);
    if (cached && Date.now() - cached.at < CURRENT_SEASON_TTL_MS) {
      return cached.request;
    }
    const entry = { request: null, at: Date.now() };
    entry.request = apiClient
      .get(`/api/${sport}/${league}/seasons/current`)
      .catch((err) => {
        // Evict only OUR entry — a TTL-expired request rejecting late must
        // not delete a newer in-flight replacement.
        if (currentSeasonCache.get(key) === entry) {
          currentSeasonCache.delete(key);
        }
        throw err;
      });
    currentSeasonCache.set(key, entry);
    return entry.request;
  },
};

export default SeasonApi;
