WITH current_week AS (
  SELECT sw."Id" AS "SeasonWeekId",
         sw."Number" AS "WeekNumber",
         sp."TypeCode" AS "SeasonPhaseTypeCode",
         s."Id" AS "SeasonId",
         s."Year" AS "SeasonYear"
  FROM public."Season" s
  JOIN public."SeasonWeek" sw ON sw."SeasonId" = s."Id"
  JOIN public."SeasonPhase" sp ON sp."Id" = sw."SeasonPhaseId"
  WHERE sw."StartDate" <= @NowUtc AND sw."EndDate" > @NowUtc
  ORDER BY sw."StartDate"
  LIMIT 1
)
SELECT
  cw."SeasonWeekId",
  cw."SeasonYear" AS "SeasonYear",
  cw."WeekNumber" AS "SeasonWeek",
  cw."SeasonPhaseTypeCode",
  c."Id" AS "ContestId",
  cn."Headline" AS "Headline",
  c."StartDateUtc" AS "StartDateUtc",
  cs."StatusTypeName" AS "Status",
  cs."StatusDescription" AS "StatusDescription",
  v."Name" AS "VenueName", v."City" AS "VenueCity", v."State" AS "VenueState",
  v."Latitude" AS "VenueLatitude", v."Longitude" AS "VenueLongitude",
  fAway."Slug" AS "AwaySlug", fAway."ColorCodeHex" AS "AwayColor",
  fAway."Abbreviation" AS "AwayAbbreviation", fsrdAway."Current" AS "AwayRank",
  fsAway."Wins" AS "AwayWins", fsAway."Losses" AS "AwayLosses",
  fsAway."ConferenceWins" AS "AwayConferenceWins", fsAway."ConferenceLosses" AS "AwayConferenceLosses",
  gsAway."Slug" AS "AwayConferenceSlug", fsAway."GroupSeasonMap" AS "AwayGroupSeasonMap",
  fHome."Slug" AS "HomeSlug", fHome."ColorCodeHex" AS "HomeColor",
  fHome."Abbreviation" AS "HomeAbbreviation", fsrdHome."Current" AS "HomeRank",
  fsHome."Wins" AS "HomeWins", fsHome."Losses" AS "HomeLosses",
  fsHome."ConferenceWins" AS "HomeConferenceWins", fsHome."ConferenceLosses" AS "HomeConferenceLosses",
  gsHome."Slug" AS "HomeConferenceSlug", fsHome."GroupSeasonMap" AS "HomeGroupSeasonMap",
  co."Details" AS "Spread", (co."Spread" * -1) AS "AwaySpread",
  co."Spread" AS "HomeSpread", co."OverUnder", co."OverOdds", co."UnderOdds"
FROM current_week cw
INNER JOIN public."Contest" c ON c."SeasonWeekId" = cw."SeasonWeekId"
INNER JOIN public."Competition" comp ON comp."ContestId" = c."Id"
LEFT JOIN LATERAL (
  -- At most ONE event note per competition. A plain join returned the
  -- contest once per note, and ESPN bowl renames left two notes on six
  -- 2026 bowls, which failed league schedule sync on duplicate contests.
  SELECT n."Headline"
  FROM public."CompetitionNote" n
  WHERE n."CompetitionId" = comp."Id" AND n."Type" = 'event'
  ORDER BY n."CreatedUtc" DESC
  LIMIT 1
) cn ON TRUE
LEFT JOIN LATERAL (
  SELECT *
  FROM public."CompetitionOdds"
  WHERE "CompetitionId" = comp."Id"
    AND "ProviderId" IN ('{PreferredOddsProviderId}', '{FallbackOddsProviderId}')
  ORDER BY CASE WHEN "ProviderId" = '{PreferredOddsProviderId}' THEN 1 ELSE 2 END
  LIMIT 1
) co ON TRUE
LEFT JOIN public."CompetitionStatus" cs ON cs."CompetitionId" = comp."Id"
LEFT JOIN public."Venue" v ON v."Id" = c."VenueId"
INNER JOIN public."FranchiseSeason" fsAway ON fsAway."Id" = c."AwayTeamFranchiseSeasonId"
INNER JOIN public."Franchise" fAway ON fAway."Id" = fsAway."FranchiseId"
INNER JOIN public."GroupSeason" gsAway ON gsAway."Id" = fsAway."GroupSeasonId"
INNER JOIN public."FranchiseSeason" fsHome ON fsHome."Id" = c."HomeTeamFranchiseSeasonId"
INNER JOIN public."Franchise" fHome ON fHome."Id" = fsHome."FranchiseId"
INNER JOIN public."GroupSeason" gsHome ON gsHome."Id" = fsHome."GroupSeasonId"
INNER JOIN public."SeasonWeek" sw ON sw."Id" = c."SeasonWeekId"
INNER JOIN public."Season" s ON s."Id" = sw."SeasonId"
LEFT JOIN LATERAL (
  -- Rank via poll_rank_asof — the single poll-rank definition (see the
  -- PollRankAsofFunction migration): the poll in effect at kickoff,
  -- this team's entry in it, or NULL = honestly unranked.
  SELECT public.poll_rank_asof(fsAway."Id", fsAway."SeasonYear", c."StartDateUtc") AS "Current"
) fsrdAway ON TRUE
LEFT JOIN LATERAL (
  -- Rank via poll_rank_asof — the single poll-rank definition (see the
  -- PollRankAsofFunction migration): the poll in effect at kickoff,
  -- this team's entry in it, or NULL = honestly unranked.
  SELECT public.poll_rank_asof(fsHome."Id", fsHome."SeasonYear", c."StartDateUtc") AS "Current"
) fsrdHome ON TRUE
ORDER BY c."StartDateUtc", fHome."Slug"
