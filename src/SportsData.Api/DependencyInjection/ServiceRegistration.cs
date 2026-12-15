using Hangfire;

using FluentValidation;

using SportsData.Api.Application.Leagues.Commands.BackfillLeagueScores;
using SportsData.Api.Application.Athletes.Queries.GetAthleteDetails;
using SportsData.Api.Application.Athletes.Queries.GetPickemAthletes;
using SportsData.Api.Application.UI.PlayerLineups.Commands.ClearLineupSlot;
using SportsData.Api.Application.UI.PlayerLineups.Commands.UpsertLineupSlot;
using SportsData.Api.Application.UI.PlayerLineups.Queries.GetMyPlayerLineup;
using SportsData.Api.Application.Notifications.Commands.SendTestPushNotification;
using SportsData.Api.Application.MetricBot.Jobs;
using SportsData.Api.Application.Previews;
using SportsData.Api.Application.Scoring;
using SportsData.Api.Application.UI.Articles.Queries.GetArticleById;
using SportsData.Api.Application.UI.Articles.Queries.GetArticles;
using SportsData.Api.Application.Franchises.Queries.GetFranchises;
using SportsData.Api.Application.Franchises.Queries.GetFranchiseById;
using SportsData.Api.Application.Franchises.Seasons.Queries.GetFranchiseSeasons;
using SportsData.Api.Application.Franchises.Seasons.Queries.GetFranchiseSeasonById;
using SportsData.Api.Application.Contests.Queries.GetContestById;
using SportsData.Api.Application.Contests.Queries.GetContestHistory;
using SportsData.Api.Application.Venues.Queries.GetVenues;
using SportsData.Api.Application.Venues.Queries.GetVenueById;
using SportsData.Api.Application.UI.Conferences.Queries.GetConferenceNamesAndSlugs;
using SportsData.Api.Infrastructure.Refs;
using SportsData.Api.Application.Contests.Commands.ReenrichContest;
using SportsData.Api.Application.UI.Contest.Commands.FinalizeContest;
using SportsData.Api.Application.UI.Contest.Commands.RefreshContest;
using SportsData.Api.Application.UI.Contest.Commands.RefreshContestMedia;
using SportsData.Api.Application.UI.Contest.Commands.SubmitContestPredictions;
using SportsData.Api.Application.UI.Contest.Queries.GetContestOverview;
using SportsData.Api.Application.UI.Contest.Queries.GetContestPlayLog;
using SportsData.Api.Application.UI.Leaderboard.Queries.GetLeaderboard;
using SportsData.Api.Application.UI.Leaderboard.Queries.GetLeaderboardWidget;
using SportsData.Api.Application.UI.Leagues.Authorization;
using SportsData.Api.Application.UI.Leagues.Commands.AddMatchup;
using SportsData.Api.Application.UI.Leagues.Commands.CreateBaseballMlbLeague;
using SportsData.Api.Application.UI.Leagues.Commands.CreateFootballNcaaLeague;
using SportsData.Api.Application.UI.Leagues.Commands.CreateFootballNflLeague;
using SportsData.Api.Application.UI.Leagues.Commands.DeleteLeague;
using SportsData.Api.Application.UI.Leagues.Commands.GenerateLeagueWeekPreviews;
using SportsData.Api.Application.UI.Leagues.Commands.InviteUserToLeague;
using SportsData.Api.Application.UI.Leagues.Commands.JoinLeague;
using SportsData.Api.Application.UI.Leagues.Commands.SendLeagueInvite;
using SportsData.Api.Application.UI.Leagues.Queries.GetInviteableUsers;
using SportsData.Api.Application.UI.Leagues.Queries.GetLeagueById;
using SportsData.Api.Application.UI.Leagues.Queries.GetLeagueScoresByWeek;
using SportsData.Api.Application.UI.Leagues.Queries.GetLeagueWeekMatchups;
using SportsData.Api.Application.UI.Leagues.Queries.GetLeagueWeekOverview;
using SportsData.Api.Application.UI.Leagues.Queries.GetPublicLeagues;
using SportsData.Api.Application.UI.Leagues.Queries.GetUserLeagues;
using SportsData.Api.Application.UI.Analytics.Queries.GetFranchiseSeasonMetrics;
using SportsData.Api.Application.UI.Map.Queries.GetMapMatchups;
using SportsData.Api.Application.UI.Matchups.Queries.GetMatchupPreview;
using SportsData.Api.Application.UI.Messageboard.Commands.CreateReply;
using SportsData.Api.Application.UI.Messageboard.Commands.CreateThread;
using SportsData.Api.Application.UI.Messageboard.Commands.ToggleReaction;
using SportsData.Api.Application.UI.Messageboard.Queries.GetReplies;
using SportsData.Api.Application.UI.Messageboard.Queries.GetThreads;
using SportsData.Api.Application.UI.Messageboard.Queries.GetThreadsByUserGroups;
using SportsData.Api.Application.UI.Season.Queries.GetCfpBracket;
using SportsData.Api.Application.UI.Season.Queries.GetSeasonOverview;
using SportsData.Api.Application.UI.Picks.Commands.SubmitPick;
using SportsData.Api.Application.UI.Picks.Queries.GetPickAccuracyByWeek;
using SportsData.Api.Application.UI.Picks.Queries.GetPickRecordWidget;
using SportsData.Api.Application.UI.Picks.Queries.GetUserPicksByGroupAndWeek;
using SportsData.Api.Application.UI.Rankings.Queries.GetPollRankingsByWeek;
using SportsData.Api.Application.UI.Rankings.Queries.GetRankingsByPollSeasonWeekId;
using SportsData.Api.Application.UI.Rankings.Queries.GetRankingsByPollWeek;
using SportsData.Api.Application.UI.Rankings.Queries.GetRankingsBySeasonYear;
using SportsData.Api.Application.UI.TeamCard;
using SportsData.Api.Application.UI.TeamCard.Queries.GetTeamCard;
using SportsData.Api.Application.UI.TeamCard.Queries.GetTeamMetrics;
using SportsData.Api.Application.UI.TeamCard.Queries.GetTeamFinalizedGames;
using SportsData.Api.Application.UI.TeamCard.Queries.GetTeamStatistics;
using SportsData.Api.Application.User;
using SportsData.Api.Application.User.Commands.DeleteAccount;
using SportsData.Api.Application.User.Commands.UpdateDisplayName;
using SportsData.Api.Application.User.Commands.UpdateNotificationPreferences;
using SportsData.Api.Application.User.Commands.UpdateUsername;
using SportsData.Api.Application.MiniGames.Commands.SubmitMiniGameResults;
using SportsData.Api.Application.MiniGames.Queries.GetMiniGameStats;
using SportsData.Api.Application.User.Commands.UpdateUserOptions;
using SportsData.Api.Application.User.Commands.UpdateUserTimezone;
using SportsData.Api.Application.User.Commands.UpsertUser;
using SportsData.Api.Application.User.Queries.GetMe;
using SportsData.Api.Application.User.Queries.GetNotificationPreferences;
using SportsData.Api.Application.User.Queries.GetUserOptions;
using SportsData.Api.Config;
using SportsData.Api.Infrastructure.Auth;
using SportsData.Api.Infrastructure.Notifications;
using SportsData.Api.Infrastructure.Prompts;
using SportsData.Core.Common;
using SportsData.Core.DependencyInjection;
using SportsData.Core.Processing;

using SportsData.Api.Application.Common.Enums;
using SportsData.Api.Application.Contests.Commands.GenerateGameRecap;
using SportsData.Api.Application.Scoring.Jobs.PickScoringAudit;
using SportsData.Api.Application.Scoring.Jobs.PickScoring;
using SportsData.Api.Application.Contests.Jobs.ContestRecap;
using SportsData.Api.Application.Diagnostics.Queries.GetAiResponse;
using SportsData.Api.Application.Diagnostics.Queries.GetCompetitionsWithoutCompetitors;
using SportsData.Api.Application.Diagnostics.Queries.GetCompetitionsWithoutDrives;
using SportsData.Api.Application.Diagnostics.Queries.GetCompetitionsWithoutMetrics;
using SportsData.Api.Application.Diagnostics.Queries.GetCompetitionsWithoutPlays;
using SportsData.Api.Application.Franchises.Seasons.Queries.GetSeasonContests;
using SportsData.Api.Application.Leagues.Jobs;
using SportsData.Api.Application.Leagues.Jobs.LeagueJoinExpiry;
using SportsData.Api.Application.LoadTests.Commands.GenerateLoadTest;
using SportsData.Api.Application.LoadTests.Jobs;
using SportsData.Api.Application.Matchups.Commands.BackfillMatchupOddsPricing;
using SportsData.Api.Application.Matchups.Commands.RefreshWeekMatchups;
using SportsData.Api.Application.Matchups.Jobs.ApplyMatchupOdds;
using SportsData.Api.Application.Matchups.Jobs.BootstrapLeagueMatchups;
using SportsData.Api.Application.Matchups.Jobs.MatchupRecordAudit;
using SportsData.Api.Application.Matchups.Jobs.MatchupScheduling;
using SportsData.Api.Application.Models.Commands.CreateModel;
using SportsData.Api.Application.Models.Commands.CreateModelFamily;
using SportsData.Api.Application.Models.Commands.CreateModelProvider;
using SportsData.Api.Application.Models.Commands.SetDefaultModel;
using SportsData.Api.Application.Models.Commands.UpdateModel;
using SportsData.Api.Application.Models.Queries.GetModelById;
using SportsData.Api.Application.Models.Queries.GetModelFamilies;
using SportsData.Api.Application.Models.Queries.GetModelProviders;
using SportsData.Api.Application.Models.Queries.GetModels;
using SportsData.Api.Application.Previews.Commands.ApproveMatchupPreview;
using SportsData.Api.Application.Previews.Commands.RejectMatchupPreview;
using SportsData.Api.Application.Previews.Commands.UpsertMatchupPreview;
using SportsData.Api.Application.Previews.Jobs.Generation;
using SportsData.Api.Application.Previews.Queries.AuditAi;
using SportsData.Api.Application.Previews.Queries.GetMatchupPreviewCaptures;
using SportsData.Api.Application.Prompts.Commands.CreatePrompt;
using SportsData.Api.Application.Prompts.Commands.ImportPromptFromBlob;
using SportsData.Api.Application.Prompts.Commands.SetDefaultPrompt;
using SportsData.Api.Application.Prompts.Commands.UpdatePrompt;
using SportsData.Api.Application.Prompts.Queries.GetPromptById;
using SportsData.Api.Application.Prompts.Queries.GetPrompts;
using SportsData.Api.Application.Scoring.Jobs.LeagueWeekScoring;
using SportsData.Api.Application.Synthetics.Commands.RefreshAiExistence;
using SportsData.Api.Application.Synthetics;

namespace SportsData.Api.DependencyInjection
{
    public static class ServiceRegistration
    {
        public static IServiceCollection AddLocalServices(this IServiceCollection services, Sport mode)
        {
            services.AddDataPersistenceExternal();

            // League Commands
            services.AddScoped<IAddMatchupCommandHandler, AddMatchupCommandHandler>();
            services.AddScoped<
                Application.UI.Leagues.Commands.CloneLeague.ICloneLeagueCommandHandler,
                Application.UI.Leagues.Commands.CloneLeague.CloneLeagueCommandHandler>();
            services.AddScoped<ICreateFootballNcaaLeagueCommandHandler, CreateFootballNcaaLeagueCommandHandler>();
            services.AddScoped<ICreateFootballNflLeagueCommandHandler, CreateFootballNflLeagueCommandHandler>();
            services.AddScoped<Application.UI.Leagues.Commands.CreatePlayerLeague.ICreatePlayerLeagueCommandHandler,
                Application.UI.Leagues.Commands.CreatePlayerLeague.CreatePlayerLeagueCommandHandler>();
            services.AddScoped<FluentValidation.IValidator<Application.UI.Leagues.Commands.CreatePlayerLeague.CreatePlayerLeagueCommand>,
                Application.UI.Leagues.Commands.CreatePlayerLeague.CreatePlayerLeagueCommandValidator>();
            services.AddScoped<ICreateBaseballMlbLeagueCommandHandler, CreateBaseballMlbLeagueCommandHandler>();
            services.AddScoped<IDeleteLeagueCommandHandler, DeleteLeagueCommandHandler>();
            services.AddScoped<IGenerateLeagueWeekPreviewsCommandHandler, GenerateLeagueWeekPreviewsCommandHandler>();
            services.AddScoped<IJoinLeagueCommandHandler, JoinLeagueCommandHandler>();
            services.AddScoped<ISendLeagueInviteCommandHandler, SendLeagueInviteCommandHandler>();
            services.AddScoped<IInviteUserToLeagueCommandHandler, InviteUserToLeagueCommandHandler>();
            services.AddScoped<
                Application.UI.Leagues.Commands.AcceptLeagueInvitation.IAcceptLeagueInvitationCommandHandler,
                Application.UI.Leagues.Commands.AcceptLeagueInvitation.AcceptLeagueInvitationCommandHandler>();
            services.AddScoped<
                Application.UI.Leagues.Commands.DeclineLeagueInvitation.IDeclineLeagueInvitationCommandHandler,
                Application.UI.Leagues.Commands.DeclineLeagueInvitation.DeclineLeagueInvitationCommandHandler>();

            // League creation availability gate (config-driven; used by the create
            // guard and the /ui/leagues/creation-availability endpoint).
            services.AddScoped<
                Application.UI.Leagues.ILeagueCreationAvailability,
                Application.UI.Leagues.LeagueCreationAvailability>();

            // League Queries
            // Single authority for by-group authorization — see
            // docs/audit/league-authorization-idor.md.
            services.AddScoped<ILeagueMembershipGuard, LeagueMembershipGuard>();
            services.AddScoped<
                Application.UI.Leagues.Queries.GetPendingInvitations.IGetPendingInvitationsQueryHandler,
                Application.UI.Leagues.Queries.GetPendingInvitations.GetPendingInvitationsQueryHandler>();

            // The ops proxy's named client: redirects are NOT followed (an
            // allowlisted upstream must not bounce the relay to an
            // unvalidated target) and cookies are NOT retained (the pooled
            // handler would otherwise replay upstream Set-Cookie values on
            // later relays to the same host). The relay goes exactly where
            // the allowlist said, carries nothing it wasn't given, or goes
            // nowhere.
            //
            // No BaseAddress on purpose: the target varies PER REQUEST
            // (service x sport mode), so the controller resolves the full
            // URI per call from the same AppConfig-backed CommonConfig keys
            // the typed client factories use, then verifies the resolved
            // base actually owns the final URI.
            services.AddHttpClient(nameof(Application.Ops.OpsController))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false
                });
            services.AddScoped<IGetLeagueByIdQueryHandler, GetLeagueByIdQueryHandler>();
            services.AddScoped<
                Application.UI.Leagues.Queries.GetLeagueGameDates.IGetLeagueGameDatesQueryHandler,
                Application.UI.Leagues.Queries.GetLeagueGameDates.GetLeagueGameDatesQueryHandler>();
            services.AddScoped<IGetInviteableUsersQueryHandler, GetInviteableUsersQueryHandler>();
            services.AddScoped<IGetLeagueScoresByWeekQueryHandler, GetLeagueScoresByWeekQueryHandler>();
            services.AddScoped<IGetLeagueWeekMatchupsQueryHandler, GetLeagueWeekMatchupsQueryHandler>();
            services.AddScoped<ILeagueWeekMatchupsCache, LeagueWeekMatchupsCache>();
            services.AddScoped<ILeagueWeekMatchupsCacheInvalidator, LeagueWeekMatchupsCacheInvalidator>();
            services.AddScoped<IGetLeagueWeekOverviewQueryHandler, GetLeagueWeekOverviewQueryHandler>();
            services.AddScoped<IGetPublicLeaguesQueryHandler, GetPublicLeaguesQueryHandler>();
            services.AddScoped<IGetUserLeaguesQueryHandler, GetUserLeaguesQueryHandler>();

            // StatBot Advisor (docs/features/statbot-advisor.md)
            services.AddScoped<
                Application.UI.Picks.Advisor.Planner.IPickAdvisorPlanner,
                Application.UI.Picks.Advisor.Planner.PickAdvisorPlanner>();
            services.AddScoped<
                Application.UI.Picks.Advisor.IPickAdviceService,
                Application.UI.Picks.Advisor.PickAdviceService>();
            services.AddScoped<
                Application.UI.Picks.Advisor.Queries.GetPickAdvice.IGetPickAdviceQueryHandler,
                Application.UI.Picks.Advisor.Queries.GetPickAdvice.GetPickAdviceQueryHandler>();

            // Pick Import (cross-league)
            services.AddScoped<
                Application.UI.Picks.PickImport.Planner.IPickImportPlanner,
                Application.UI.Picks.PickImport.Planner.PickImportPlanner>();
            services.AddScoped<
                Application.UI.Picks.PickImport.Planner.IPickImportPlanService,
                Application.UI.Picks.PickImport.Planner.PickImportPlanService>();
            services.AddScoped<
                Application.UI.Picks.PickImport.Queries.GetPickImportPreview.IGetPickImportPreviewQueryHandler,
                Application.UI.Picks.PickImport.Queries.GetPickImportPreview.GetPickImportPreviewQueryHandler>();
            services.AddScoped<
                Application.UI.Picks.PickImport.Queries.GetPickImportSources.IGetPickImportSourcesQueryHandler,
                Application.UI.Picks.PickImport.Queries.GetPickImportSources.GetPickImportSourcesQueryHandler>();
            services.AddScoped<
                Application.UI.Picks.PickImport.Commands.ImportPicks.IImportPicksCommandHandler,
                Application.UI.Picks.PickImport.Commands.ImportPicks.ImportPicksCommandHandler>();

            // Public Results Queries
            services.AddScoped<
                SportsData.Api.Application.UI.Results.Queries.GetSeasonResults.IGetSeasonResultsQueryHandler,
                SportsData.Api.Application.UI.Results.Queries.GetSeasonResults.GetSeasonResultsQueryHandler>();

            // Admin Commands
            services.AddScoped<IBackfillLeagueScoresCommandHandler, BackfillLeagueScoresCommandHandler>();
            services.AddScoped<
                Application.Matchups.Commands.BackfillMatchupOddsPricing.IBackfillMatchupOddsPricingCommandHandler,
                Application.Matchups.Commands.BackfillMatchupOddsPricing.BackfillMatchupOddsPricingCommandHandler>();
            // Hangfire resolves the per-contest job by interface.
            services.AddScoped<
                Application.Matchups.Commands.BackfillMatchupOddsPricing.IApplyMatchupOddsPricing,
                Application.Matchups.Commands.BackfillMatchupOddsPricing.ApplyMatchupOddsPricingHandler>();
            services.AddScoped<
                Application.Picks.Commands.BackfillUserPickBetPoints.IBackfillUserPickBetPointsCommandHandler,
                Application.Picks.Commands.BackfillUserPickBetPoints.BackfillUserPickBetPointsCommandHandler>();
            // Hangfire resolves the per-contest job by interface.
            services.AddScoped<
                Application.Picks.Commands.BackfillUserPickBetPoints.IApplyUserPickBetPoints,
                Application.Picks.Commands.BackfillUserPickBetPoints.ApplyUserPickBetPointsHandler>();
            services.AddScoped<IGenerateGameRecapCommandHandler, GenerateGameRecapCommandHandler>();
            services.AddScoped<IGenerateLoadTestCommandHandler, GenerateLoadTestCommandHandler>();
            services.AddScoped<IReenrichContestCommandHandler, ReenrichContestCommandHandler>();
            services.AddScoped<IRefreshAiExistenceCommandHandler, RefreshAiExistenceCommandHandler>();
            services.AddScoped<ISendTestPushNotificationCommandHandler, SendTestPushNotificationCommandHandler>();
            services.AddScoped<
                SportsData.Api.Application.UI.Devices.Commands.RegisterDevice.IRegisterDeviceCommandHandler,
                SportsData.Api.Application.UI.Devices.Commands.RegisterDevice.RegisterDeviceCommandHandler>();
            services.AddScoped<
                SportsData.Api.Application.UI.Devices.Commands.UnregisterDevice.IUnregisterDeviceCommandHandler,
                SportsData.Api.Application.UI.Devices.Commands.UnregisterDevice.UnregisterDeviceCommandHandler>();
            services.AddScoped<IUpsertMatchupPreviewCommandHandler, UpsertMatchupPreviewCommandHandler>();

            // Notifications
            services.AddScoped<SportsData.Api.Infrastructure.Notifications.IPushNotificationSender,
                SportsData.Api.Infrastructure.Notifications.FirebasePushNotificationSender>();

            // Admin Jobs
            services.AddScoped<SportsData.Api.Application.LoadTests.Jobs.IPublishLoadTestEventsJob, SportsData.Api.Application.LoadTests.Jobs.PublishLoadTestEventsJob>();

            // Admin Queries
            services.AddScoped<IAuditAiQueryHandler, AuditAiQueryHandler>();
            services.AddScoped<IGetAiResponseQueryHandler, GetAiResponseQueryHandler>();
            services.AddScoped<IGetCompetitionsWithoutCompetitorsQueryHandler, GetCompetitionsWithoutCompetitorsQueryHandler>();
            services.AddScoped<IGetCompetitionsWithoutPlaysQueryHandler, GetCompetitionsWithoutPlaysQueryHandler>();
            services.AddScoped<IGetCompetitionsWithoutDrivesQueryHandler, GetCompetitionsWithoutDrivesQueryHandler>();
            services.AddScoped<IGetCompetitionsWithoutMetricsQueryHandler, GetCompetitionsWithoutMetricsQueryHandler>();
            services.AddScoped<SportsData.Api.Application.Previews.Queries.GetMatchupPreview.IGetMatchupPreviewQueryHandler,
                SportsData.Api.Application.Previews.Queries.GetMatchupPreview.GetMatchupPreviewQueryHandler>();
            services.AddScoped<SportsData.Api.Application.Previews.Queries.GetMatchupPreviewCaptures.IGetMatchupPreviewCapturesQueryHandler,
                SportsData.Api.Application.Previews.Queries.GetMatchupPreviewCaptures.GetMatchupPreviewCapturesQueryHandler>();
            services.AddScoped<SportsData.Api.Application.Contests.Queries.GetMatchupForContest.IGetMatchupForContestQueryHandler,
                SportsData.Api.Application.Contests.Queries.GetMatchupForContest.GetMatchupForContestQueryHandler>();
            services.AddScoped<SportsData.Api.Application.Leagues.Queries.GetLeagueWeekContests.IGetLeagueWeekContestsQueryHandler,
                SportsData.Api.Application.Leagues.Queries.GetLeagueWeekContests.GetLeagueWeekContestsQueryHandler>();
            services.AddScoped<SportsData.Api.Application.Models.Queries.GetModelLabMatrix.IGetModelLabMatrixQueryHandler,
                SportsData.Api.Application.Models.Queries.GetModelLabMatrix.GetModelLabMatrixQueryHandler>();

            // Analytics Queries
            services.AddScoped<IGetFranchiseSeasonMetricsQueryHandler, GetFranchiseSeasonMetricsQueryHandler>();
            services.AddScoped<Application.UI.Analytics.Queries.GetAthleteSeasonLeaders.IGetAthleteSeasonLeadersQueryHandler,
                Application.UI.Analytics.Queries.GetAthleteSeasonLeaders.GetAthleteSeasonLeadersQueryHandler>();
            services.AddScoped<Application.UI.Analytics.Queries.GetFranchiseSplits.IGetFranchiseSplitsQueryHandler,
                Application.UI.Analytics.Queries.GetFranchiseSplits.GetFranchiseSplitsQueryHandler>();

            // Articles Queries
            services.AddScoped<IGetArticlesQueryHandler, GetArticlesQueryHandler>();
            services.AddScoped<IGetArticleByIdQueryHandler, GetArticleByIdQueryHandler>();

            // Franchises Queries
            services.AddScoped<IGetFranchisesQueryHandler, GetFranchisesQueryHandler>();
            services.AddScoped<IGetFranchiseByIdQueryHandler, GetFranchiseByIdQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonsQueryHandler, GetFranchiseSeasonsQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonByIdQueryHandler, GetFranchiseSeasonByIdQueryHandler>();
            services.AddScoped<
                Application.Franchises.Seasons.Commands.EnrichFranchiseSeason.IEnrichFranchiseSeasonCommandHandler,
                Application.Franchises.Seasons.Commands.EnrichFranchiseSeason.EnrichFranchiseSeasonCommandHandler>();
            services.AddScoped<
                FluentValidation.IValidator<Application.Franchises.Seasons.Commands.EnrichFranchiseSeason.EnrichFranchiseSeasonCommand>,
                Application.Franchises.Seasons.Commands.EnrichFranchiseSeason.EnrichFranchiseSeasonCommandValidator>();
            services.AddScoped<
                Application.Franchises.Seasons.Commands.SourceFranchiseSeason.ISourceFranchiseSeasonCommandHandler,
                Application.Franchises.Seasons.Commands.SourceFranchiseSeason.SourceFranchiseSeasonCommandHandler>();
            services.AddScoped<
                FluentValidation.IValidator<Application.Franchises.Seasons.Commands.SourceFranchiseSeason.SourceFranchiseSeasonCommand>,
                Application.Franchises.Seasons.Commands.SourceFranchiseSeason.SourceFranchiseSeasonCommandValidator>();
            services.AddScoped<IGetSeasonContestsQueryHandler, GetSeasonContestsQueryHandler>();
            services.AddScoped<IGetContestByIdQueryHandler, GetContestByIdQueryHandler>();
            services.AddScoped<IGetContestHistoryQueryHandler, GetContestHistoryQueryHandler>();

            // Venues Queries
            services.AddScoped<IGetVenuesQueryHandler, GetVenuesQueryHandler>();
            services.AddScoped<IGetVenueByIdQueryHandler, GetVenueByIdQueryHandler>();

            // Seasons Queries
            services.AddScoped<
                Application.Seasons.Queries.GetCurrentSeason.IGetCurrentSeasonQueryHandler,
                Application.Seasons.Queries.GetCurrentSeason.GetCurrentSeasonQueryHandler>();

            // Conferences Queries
            services.AddScoped<IGetConferenceNamesAndSlugsQueryHandler, GetConferenceNamesAndSlugsQueryHandler>();

            // Contest Commands
            services.AddScoped<IRefreshContestCommandHandler, RefreshContestCommandHandler>();
            services.AddScoped<IRefreshContestMediaCommandHandler, RefreshContestMediaCommandHandler>();
            services.AddScoped<IFinalizeContestCommandHandler, FinalizeContestCommandHandler>();
            services.AddScoped<ISubmitContestPredictionsCommandHandler, SubmitContestPredictionsCommandHandler>();

            // Contest Queries
            services.AddScoped<IGetContestOverviewQueryHandler, GetContestOverviewQueryHandler>();
            services.AddScoped<IGetContestPlayLogQueryHandler, GetContestPlayLogQueryHandler>();

            // Season Queries
            services.AddScoped<IGetSeasonOverviewQueryHandler, GetSeasonOverviewQueryHandler>();
            services.AddScoped<IGetCfpBracketQueryHandler, GetCfpBracketQueryHandler>();

            // Leaderboard Queries
            services.AddScoped<IGetLeaderboardQueryHandler, GetLeaderboardQueryHandler>();
            services.AddScoped<IGetLeaderboardWidgetQueryHandler, GetLeaderboardWidgetQueryHandler>();

            // Matchups Queries
            services.AddScoped<IGetMatchupPreviewQueryHandler, GetMatchupPreviewQueryHandler>();

            // Messageboard Commands
            services.AddScoped<ICreateThreadCommandHandler, CreateThreadCommandHandler>();
            services.AddScoped<ICreateReplyCommandHandler, CreateReplyCommandHandler>();
            services.AddScoped<IToggleReactionCommandHandler, ToggleReactionCommandHandler>();

            // Messageboard Queries
            services.AddScoped<IGetThreadsByUserGroupsQueryHandler, GetThreadsByUserGroupsQueryHandler>();
            services.AddScoped<IGetThreadsQueryHandler, GetThreadsQueryHandler>();
            services.AddScoped<IGetRepliesQueryHandler, GetRepliesQueryHandler>();

            // Picks Commands
            services.AddScoped<ISubmitPickCommandHandler, SubmitPickCommandHandler>();

            // Picks Queries
            services.AddScoped<IGetUserPicksByGroupAndWeekQueryHandler, GetUserPicksByGroupAndWeekQueryHandler>();
            services.AddScoped<IGetPickRecordWidgetQueryHandler, GetPickRecordWidgetQueryHandler>();
            services.AddScoped<IGetPickAccuracyByWeekQueryHandler, GetPickAccuracyByWeekQueryHandler>();

            services.AddScoped<IGenerateMatchupPreviews, MatchupPreviewProcessor>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IProvideBackgroundJobs, BackgroundJobProvider>();
            services.AddScoped<IScheduleGroupWeekMatchups, MatchupScheduleProcessor>();
            services.AddScoped<IAuditMatchupRecords, MatchupRecordAuditProcessor>();
            services.AddScoped<IApplyMatchupOdds, MatchupOddsProcessor>();
            services.AddScoped<IRefreshWeekMatchupsCommandHandler, RefreshWeekMatchupsCommandHandler>();
            services.AddScoped<IValidator<RefreshWeekMatchupsCommand>, RefreshWeekMatchupsCommandValidator>();
            services.AddScoped<IBootstrapLeagueMatchups, BootstrapLeagueMatchupsProcessor>();
            services.AddScoped<IScorePicks, PickScoringProcessor>();
            services.AddScoped<IInvalidatePickAudits, PickAuditInvalidator>();
            services.AddScoped<IScoreLeagueWeeks, LeagueWeekScoringProcessor>();
            
            // HATEOAS Ref Generator (external API)
            services.AddSingleton<IGenerateApiResourceRefs, ApiResourceRefGenerator>();

            // Athlete Queries
            services.AddScoped<IGetAthleteDetailsQueryHandler, GetAthleteDetailsQueryHandler>();
            services.AddScoped<IGetPickemAthletesQueryHandler, GetPickemAthletesQueryHandler>();
            services.AddScoped<FluentValidation.IValidator<GetPickemAthletesQuery>, GetPickemAthletesQueryValidator>();

            // Player Lineups (Player Pick'em roster persistence)
            services.AddScoped<IGetMyPlayerLineupQueryHandler, GetMyPlayerLineupQueryHandler>();
            services.AddScoped<IUpsertLineupSlotCommandHandler, UpsertLineupSlotCommandHandler>();
            services.AddScoped<IClearLineupSlotCommandHandler, ClearLineupSlotCommandHandler>();
            services.AddScoped<Application.UI.PlayerLineups.Scoring.IPlayerLineupScorer,
                Application.UI.PlayerLineups.Scoring.PlayerLineupScorer>();
            services.AddScoped<Application.UI.PlayerLineups.Queries.GetLeagueWeekLineups.IGetLeagueWeekLineupsQueryHandler,
                Application.UI.PlayerLineups.Queries.GetLeagueWeekLineups.GetLeagueWeekLineupsQueryHandler>();
            services.AddScoped<FluentValidation.IValidator<Application.UI.PlayerLineups.Queries.GetLeagueWeekLineups.GetLeagueWeekLineupsQuery>,
                Application.UI.PlayerLineups.Queries.GetLeagueWeekLineups.GetLeagueWeekLineupsQueryValidator>();
            services.AddScoped<Application.UI.PlayerLineups.Queries.GetPlayerStandings.IGetPlayerStandingsQueryHandler,
                Application.UI.PlayerLineups.Queries.GetPlayerStandings.GetPlayerStandingsQueryHandler>();
            services.AddScoped<FluentValidation.IValidator<Application.UI.PlayerLineups.Queries.GetPlayerStandings.GetPlayerStandingsQuery>,
                Application.UI.PlayerLineups.Queries.GetPlayerStandings.GetPlayerStandingsQueryValidator>();
            services.AddScoped<Application.Internal.Queries.GetContestIdsInLeagues.IGetContestIdsInLeaguesQueryHandler,
                Application.Internal.Queries.GetContestIdsInLeagues.GetContestIdsInLeaguesQueryHandler>();
            services.AddScoped<FluentValidation.IValidator<Application.Internal.Queries.GetContestIdsInLeagues.GetContestIdsInLeaguesQuery>,
                Application.Internal.Queries.GetContestIdsInLeagues.GetContestIdsInLeaguesQueryValidator>();
            services.AddScoped<FluentValidation.IValidator<UpsertLineupSlotCommand>, UpsertLineupSlotCommandValidator>();
            services.AddScoped<FluentValidation.IValidator<ClearLineupSlotCommand>, ClearLineupSlotCommandValidator>();

            // TeamCard Queries
            services.AddScoped<IGetTeamCardQueryHandler, GetTeamCardQueryHandler>();
            services.AddScoped<IGetTeamFinalizedGamesQueryHandler, GetTeamFinalizedGamesQueryHandler>();
            services.AddScoped<IGetTeamStatisticsQueryHandler, GetTeamStatisticsQueryHandler>();
            services.AddScoped<IGetTeamMetricsQueryHandler, GetTeamMetricsQueryHandler>();
            services.AddScoped<IStatFormattingService, StatFormattingService>();

            // User Commands
            services.AddScoped<IUpsertUserCommandHandler, UpsertUserCommandHandler>();
            services.AddScoped<IUpdateUserTimezoneCommandHandler, UpdateUserTimezoneCommandHandler>();
            services.AddScoped<IUpdateUsernameCommandHandler, UpdateUsernameCommandHandler>();
            services.AddScoped<IUpdateDisplayNameCommandHandler, UpdateDisplayNameCommandHandler>();
            services.AddScoped<IDeleteAccountCommandHandler, DeleteAccountCommandHandler>();
            services.AddScoped<IUpdateNotificationPreferencesCommandHandler, UpdateNotificationPreferencesCommandHandler>();
            services.AddScoped<IUpdateUserOptionsCommandHandler, UpdateUserOptionsCommandHandler>();
            services.AddSingleton<IFirebaseUserAdmin, FirebaseUserAdmin>();

            // User Validators
            services.AddValidatorsFromAssemblyContaining<Program>();

            // User Queries
            services.AddScoped<IGetMeQueryHandler, GetMeQueryHandler>();
            services.AddScoped<IGetNotificationPreferencesQueryHandler, GetNotificationPreferencesQueryHandler>();

            // SmackBot Lab composition (docs/features/smackbot-lab.md)
            services.AddScoped<Application.SmackLab.Queries.GetSmackLabLeagues.IGetSmackLabLeaguesQueryHandler, Application.SmackLab.Queries.GetSmackLabLeagues.GetSmackLabLeaguesQueryHandler>();
            services.AddScoped<Application.SmackLab.Queries.GetSmackLabPicks.IGetSmackLabPicksQueryHandler, Application.SmackLab.Queries.GetSmackLabPicks.GetSmackLabPicksQueryHandler>();
            services.AddScoped<IGetUserOptionsQueryHandler, GetUserOptionsQueryHandler>();

            // Mini-games (docs/features/mini-game-results.md)
            services.AddScoped<ISubmitMiniGameResultsCommandHandler, SubmitMiniGameResultsCommandHandler>();
            services.AddScoped<IGetMiniGameStatsQueryHandler, GetMiniGameStatsQueryHandler>();

            services.AddScoped<IUserService, UserService>();
            services.AddScoped<MatchupPreviewGenerator>();
            services.AddScoped<MetricBotWeeklyJob>();
            services.AddScoped<MatchupScheduler>();
            // Scoped: resolves prompts from AppDataContext (text lives in the DB).
            services.AddScoped<IMatchupPreviewPromptProvider, MatchupPreviewPromptProvider>();
            services.AddScoped<ICreatePromptCommandHandler, CreatePromptCommandHandler>();
            services.AddScoped<IImportPromptFromBlobCommandHandler, ImportPromptFromBlobCommandHandler>();
            services.AddScoped<IGetPromptsQueryHandler, GetPromptsQueryHandler>();
            services.AddScoped<IGetPromptByIdQueryHandler, GetPromptByIdQueryHandler>();
            services.AddScoped<IUpdatePromptCommandHandler, UpdatePromptCommandHandler>();
            services.AddScoped<ISetDefaultPromptCommandHandler, SetDefaultPromptCommandHandler>();
            services.AddScoped<ICreateModelProviderCommandHandler, CreateModelProviderCommandHandler>();
            services.AddScoped<IGetModelProvidersQueryHandler, GetModelProvidersQueryHandler>();
            services.AddScoped<ICreateModelFamilyCommandHandler, CreateModelFamilyCommandHandler>();
            services.AddScoped<IGetModelFamiliesQueryHandler, GetModelFamiliesQueryHandler>();
            services.AddScoped<ICreateModelCommandHandler, CreateModelCommandHandler>();
            services.AddScoped<IGetModelsQueryHandler, GetModelsQueryHandler>();
            services.AddScoped<IGetModelByIdQueryHandler, GetModelByIdQueryHandler>();
            services.AddScoped<IUpdateModelCommandHandler, UpdateModelCommandHandler>();
            services.AddScoped<ISetDefaultModelCommandHandler, SetDefaultModelCommandHandler>();
            services.AddSingleton<GameRecapPromptProvider>();
            services.AddScoped<PickScoringJob>();
            services.AddScoped<LeagueWeekScoringJob>();
            services.AddScoped<LeagueDeactivationJob>();
            services.AddScoped<ILeagueJoinExpiryCalculator, LeagueJoinExpiryCalculator>();
            services.AddScoped<LeagueJoinExpiryAuditJob>();

            // TODO: Restore after Contest processing is refactored
            // services.AddScoped<ContestRecapJob>();
            // services.AddScoped<ContestRecapProcessor>();

            services.AddScoped<IPickScoringService, PickScoringService>();
            services.AddScoped<ILeagueWeekScoringService, LeagueWeekScoringService>();
            services.AddScoped<IPickScoringAudit, PickScoringAuditProcessor>();
            services.AddScoped<PickScoringAuditJob>();

            // Synthetic pick services (required by other services)
            services.AddSingleton<ISyntheticPickStyleProvider, SyntheticPickStyleProvider>();
            services.AddScoped<ISyntheticPickService, SyntheticPickService>();
            services.AddScoped<IStatBotPickWriter, StatBotPickWriter>();
            services.AddScoped<IValidator<RefreshAiExistenceCommand>, RefreshAiExistenceCommandValidator>();

            // Rankings Queries
            services.AddScoped<IGetRankingsBySeasonYearQueryHandler, GetRankingsBySeasonYearQueryHandler>();
            services.AddScoped<IGetRankingsByPollWeekQueryHandler, GetRankingsByPollWeekQueryHandler>();
            services.AddScoped<IGetRankingsByPollSeasonWeekIdQueryHandler, GetRankingsByPollSeasonWeekIdQueryHandler>();
            services.AddScoped<IGetPollRankingsByWeekQueryHandler, GetPollRankingsByWeekQueryHandler>();

            // Preview Commands
            services.AddScoped<IApproveMatchupPreviewCommandHandler, ApproveMatchupPreviewCommandHandler>();
            services.AddScoped<IRejectMatchupPreviewCommandHandler, RejectMatchupPreviewCommandHandler>();

            // Map Queries
            services.AddScoped<IGetMapMatchupsQueryHandler, GetMapMatchupsQueryHandler>();

            return services;
        }

        public static IServiceProvider ConfigureHangfireJobs(
            this IServiceProvider services,
            Sport mode)
        {
            var serviceScope = services.CreateScope();

            var recurringJobManager = serviceScope.ServiceProvider
                .GetRequiredService<IRecurringJobManager>();

            recurringJobManager.AddOrUpdate<ContestRecapJob>(
                nameof(ContestRecapJob),
                job => job.ExecuteAsync(),
                Cron.Weekly);

            // Daily backstop. Primary scoring trigger is event-driven
            // (Producer ContestCompleted → API ContestCompletedHandler enqueues
            // ContestScoringProcessor); this catches events lost in transit.
            recurringJobManager.AddOrUpdate<PickScoringJob>(
                nameof(PickScoringJob),
                job => job.ExecuteAsync(),
                Cron.Daily(9));

            // Daily backstop. Primary trigger is the tail call inside
            // ContestScoringProcessor; this catches league weeks where the
            // tail leaderboard scoring failed. 15-min stagger so it runs
            // after ContestScoringJob's enqueues have had time to process.
            recurringJobManager.AddOrUpdate<LeagueWeekScoringJob>(
                nameof(LeagueWeekScoringJob),
                job => job.ExecuteAsync(),
                Cron.Daily(9, 15));

            // Nightly soft-close of finished leagues. Stamps DeactivatedUtc on
            // leagues whose EndsOn is more than 7 days past, dropping them from
            // active surfaces. 4am UTC keeps it clear of the 2/6/9am job cluster.
            recurringJobManager.AddOrUpdate<LeagueDeactivationJob>(
                nameof(LeagueDeactivationJob),
                job => job.ExecuteAsync(),
                Cron.Daily(4));

            // Hourly: drop-week expiries refine from calendar-provisional to
            // first-kickoff-precise as weekly slates land, and this sweep is
            // also the backfill for pre-existing leagues. Cost is a handful
            // of indexed queries per active league.
            recurringJobManager.AddOrUpdate<LeagueJoinExpiryAuditJob>(
                nameof(LeagueJoinExpiryAuditJob),
                job => job.ExecuteAsync(),
                Cron.Hourly());

            recurringJobManager.AddOrUpdate<MatchupPreviewGenerator>(
                nameof(MatchupPreviewGenerator),
                job => job.ExecuteAsync(),
                Cron.Weekly);

            // deetsMeter predictions via the MetricBot service. Scheduled
            // ahead of each league's slate lock: NCAAFB games start
            // Thursday, NFL on Thursday too but its week rolls later, so
            // NCAA runs Tuesday 03:00 UTC and NFL Wednesday 03:00 UTC.
            // Hangfire (not a K8s CronJob) so the dashboard's manual
            // trigger covers ad-hoc reruns; parameterized experiment runs
            // go through POST /api/metricbot/run-week instead.
            recurringJobManager.AddOrUpdate<MetricBotWeeklyJob>(
                "MetricBotWeekly-FootballNcaa",
                job => job.ExecuteAsync(Sport.FootballNcaa),
                "0 3 * * 2");

            recurringJobManager.AddOrUpdate<MetricBotWeeklyJob>(
                "MetricBotWeekly-FootballNfl",
                job => job.ExecuteAsync(Sport.FootballNfl),
                "0 3 * * 3");

            // Per-sport, and TIME ZONE AWARE — the rest of this file is bare
            // UTC by convention, but both of these are anchored to a US
            // broadcast clock and the NCAA season crosses the November DST
            // boundary. A fixed UTC cron would land an hour off exactly when
            // the season is still running.
            //
            // NCAA: Sunday 14:30 Eastern, just after the AP poll is released at
            // 14:00. Running before the poll builds the slate from LAST week's
            // rankings, and that is sticky: the refresh path adds newly-eligible
            // matchups but never removes ones that fell out, because picks
            // against them must survive. Week 3 of 2026 was generated that way
            // and had to be deleted by hand (matchups, picks and previews).
            //
            // NFL: Tuesday 06:00 Eastern, which gives Monday Night Football
            // time to finish, finalize and enrich before the next slate is cut.
            //
            // Neither is the only path to a slate. Mid-week league creation
            // goes through PickemGroupCreated -> BootstrapLeagueMatchups, and a
            // late poll re-triggers via SeasonPollWeekCreated.
            var easternTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

            recurringJobManager.AddOrUpdate<MatchupScheduler>(
                $"{nameof(MatchupScheduler)}-{Sport.FootballNcaa}",
                job => job.ExecuteAsync(Sport.FootballNcaa),
                "30 14 * * 0",
                new RecurringJobOptions { TimeZone = easternTimeZone });

            recurringJobManager.AddOrUpdate<MatchupScheduler>(
                $"{nameof(MatchupScheduler)}-{Sport.FootballNfl}",
                job => job.ExecuteAsync(Sport.FootballNfl),
                "0 6 * * 2",
                new RecurringJobOptions { TimeZone = easternTimeZone });

            // The old sport-agnostic daily registration is gone. Hangfire keeps
            // recurring jobs until they are explicitly removed, so the previous
            // id would otherwise keep firing daily alongside the two above.
            recurringJobManager.RemoveIfExists(nameof(MatchupScheduler));

            // Per-sport historical audit of previously-scored picks. Catches
            // (a) picks scored against a contest that later finalized to a
            // different result and (b) picks still scored against an
            // unfinalized contest.
            //
            // Timing is pinned between two constraints:
            //   - AFTER games finalize. Contests finalize and enrich roughly
            //     00:00–06:00 UTC (evening ET through the latest West Coast
            //     finishes). The old 02:00–02:30 slot sat inside that window,
            //     so the audit both competed with live Producer traffic and
            //     widened the race where a correction landing mid-audit is
            //     watermarked against a stale result (see the note at the
            //     stamp site in PickScoringAuditProcessor).
            //   - BEFORE PickScoringJob at 09:00, because the audit resets
            //     ScoredAt on picks whose contest turns out not to be
            //     finalized, and that daily rescore is what picks them back
            //     up. Running after it would delay every reset a full day.
            // 08:00 clears the latest finishes with well over an hour of
            // buffer and still leaves an hour before the rescore — ample,
            // since the watermark keeps a typical night's work near zero.
            //
            // Stagger by 15 min per sport so a single sport's audit owns
            // its window in Seq — pods are separate so the lack of stagger
            // wouldn't actually collide, but staggering makes "which sport
            // is misbehaving" trivial to identify.
            recurringJobManager.AddOrUpdate<PickScoringAuditJob>(
                "PickScoringAudit-FootballNcaa",
                job => job.ExecuteAsync(Sport.FootballNcaa),
                Cron.Daily(8));

            recurringJobManager.AddOrUpdate<PickScoringAuditJob>(
                "PickScoringAudit-FootballNfl",
                job => job.ExecuteAsync(Sport.FootballNfl),
                Cron.Daily(8, 15));

            recurringJobManager.AddOrUpdate<PickScoringAuditJob>(
                "PickScoringAudit-BaseballMlb",
                job => job.ExecuteAsync(Sport.BaseballMlb),
                Cron.Daily(8, 30));

            return services;
        }
    }
}
