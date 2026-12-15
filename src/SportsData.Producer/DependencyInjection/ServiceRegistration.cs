using FluentValidation;

using Hangfire;

using SportsData.Core.Common;
using SportsData.Core.Config;
using SportsData.Core.DependencyInjection;
using SportsData.Core.Processing;
using SportsData.Producer.Application.Athletes.Commands.RequestAthleteSeasonStatisticsSourcing;
using SportsData.Producer.Application.Athletes.Queries.GetAthleteById;
using SportsData.Producer.Application.Athletes.Queries.GetAthleteMatchupSummaries;
using SportsData.Producer.Application.Competitions;
using SportsData.Producer.Application.Competitions.Commands.CalculateCompetitionMetrics;
using SportsData.Producer.Application.Competitions.Commands.EnqueueCompetitionMediaRefresh;
using SportsData.Producer.Application.Competitions.Commands.EnqueueCompetitionMetricsCalculation;
using SportsData.Producer.Application.Competitions.Commands.RefreshCompetitionDrives;
using SportsData.Producer.Application.Competitions.Commands.RefreshCompetitionMedia;
using SportsData.Producer.Application.Competitions.Commands.RefreshCompetitionMetrics;
using SportsData.Producer.Application.Competitions.Queries;
using SportsData.Producer.Application.Competitions.Queries.GetCompetitionsWithoutCompetitors;
using SportsData.Producer.Application.Competitions.Queries.GetCompetitionsWithoutDrives;
using SportsData.Producer.Application.Competitions.Queries.GetCompetitionsWithoutMetrics;
using SportsData.Producer.Application.Competitions.Queries.GetCompetitionsWithoutPlays;
using SportsData.Producer.Application.Competitions.Reconcile;
using SportsData.Producer.Application.Contests;
using SportsData.Producer.Application.Contests.Commands.FinalizeContestsBySeasonYear;
using SportsData.Producer.Application.Contests.Commands.ReenrichContest;
using SportsData.Producer.Application.Contests.Commands.RefreshContestsBySeasonYear;
using SportsData.Producer.Application.Contests.Commands.ReplayBaseballContest;
using SportsData.Producer.Application.Contests.Commands.ReplayFootballContest;
using SportsData.Producer.Application.Contests.Commands.UpdateContest;
using SportsData.Producer.Application.Contests.Consumers.ContestStartTimeUpdated;
using SportsData.Producer.Application.Contests.Jobs;
using SportsData.Producer.Application.Contests.Jobs.ContestEnrichment;
using SportsData.Producer.Application.Contests.Jobs.ContestEnrichmentAudit;
using SportsData.Producer.Application.Contests.Queries.GetContestById;
using SportsData.Producer.Application.Contests.Queries.GetContestOverview;
using SportsData.Producer.Application.Contests.Queries.GetContestPlayLog;
using SportsData.Producer.Application.Contests.Queries.GetEnteringRecordsByContestIds;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetCompletedFbsContestIds;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetContestResults;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetFinalizedContestIds;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupByContestId;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupForPreview;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupResult;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupsByContestIds;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupsForCurrentWeek;
using SportsData.Producer.Application.Contests.Queries.Matchups.GetMatchupsForSeasonWeek;
using SportsData.Producer.Application.Documents.Commands.ReprocessDeadLetterQueue;
using SportsData.Producer.Application.Documents.Processors;
using SportsData.Producer.Application.Franchises.Commands;
using SportsData.Producer.Application.Franchises.Commands.UpdateLogoDarkBg;
using SportsData.Producer.Application.Franchises.Queries.GetAllFranchises;
using SportsData.Producer.Application.Franchises.Queries.GetFranchiseById;
using SportsData.Producer.Application.Franchises.Queries.GetFranchiseLogos;
using SportsData.Producer.Application.Franchises.Queries.GetFranchiseSeasons;
using SportsData.Producer.Application.Franchises.Queries.GetSeasonContests;
using SportsData.Producer.Application.Franchises.Queries.GetTeamCard;
using SportsData.Producer.Application.Franchises.Queries.GetTeamFinalizedGames;
using SportsData.Producer.Application.Franchises.Queries.GetTeamRoster;
using SportsData.Producer.Application.FranchiseSeasonRankings.Queries.GetCurrentPolls;
using SportsData.Producer.Application.FranchiseSeasonRankings.Queries.GetPollBySeasonWeekId;
using SportsData.Producer.Application.FranchiseSeasonRankings.Queries.GetRankingsByPollByWeek;
using SportsData.Producer.Application.FranchiseSeasons.Commands.CalculateFranchiseSeasonMetrics;
using SportsData.Producer.Application.FranchiseSeasons.Commands.EnqueueFranchiseSeasonEnrichment;
using SportsData.Producer.Application.FranchiseSeasons.Commands.EnqueueFranchiseSeasonMetricsGeneration;
using SportsData.Producer.Application.FranchiseSeasons.Commands.RequestConferenceMembershipSourcing;
using SportsData.Producer.Application.FranchiseSeasons.Commands.RequestFranchiseSeasonSourcing;
using SportsData.Producer.Application.FranchiseSeasons.Jobs;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonById;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonCompetitionResults;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonMetricsById;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonMetricsBySeasonYear;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonPreviewStats;
using SportsData.Producer.Application.FranchiseSeasons.Queries.GetFranchiseSeasonStatistics;
using SportsData.Producer.Application.GroupSeasons;
using SportsData.Producer.Application.GroupSeasons.Queries.GetConferenceIdsBySlugs;
using SportsData.Producer.Application.GroupSeasons.Queries.GetFbsGroupSeasonIds;
using SportsData.Producer.Application.Images;
using SportsData.Producer.Application.Logos;
using SportsData.Producer.Application.Scores.Consumers.CompetitorScoreUpdated;
using SportsData.Producer.Application.Seasons.Queries.GetCfpBracket;
using SportsData.Producer.Application.Seasons.Queries.GetCompletedSeasonWeeks;
using SportsData.Producer.Application.Seasons.Queries.GetCurrentAndLastSeasonWeeks;
using SportsData.Producer.Application.Seasons.Queries.GetCurrentSeason;
using SportsData.Producer.Application.Seasons.Queries.GetCurrentSeasonWeek;
using SportsData.Producer.Application.Seasons.Queries.GetSeasonOverview;
using SportsData.Producer.Application.Seasons.Queries.GetSeasonWeeksByDateRange;
using SportsData.Producer.Application.SeasonWeek.Commands.EnqueueSeasonWeekContestsUpdate;
using SportsData.Producer.Application.Venues.Commands.GeocodeVenue;
using SportsData.Producer.Application.Venues.Jobs;
using SportsData.Producer.Application.Venues.Queries.GetAllVenues;
using SportsData.Producer.Application.Venues.Queries.GetVenueById;
using SportsData.Producer.Config;
using SportsData.Producer.Infrastructure.Data;
using SportsData.Producer.Infrastructure.Data.Baseball;
using SportsData.Producer.Infrastructure.Data.Common;
using SportsData.Producer.Infrastructure.Data.Football;
using SportsData.Producer.Infrastructure.Data.Golf;
using SportsData.Producer.Infrastructure.Geo;
using SportsData.Producer.Infrastructure.Sql;

namespace SportsData.Producer.DependencyInjection
{
    public static class ServiceRegistration
    {
        public static IServiceCollection AddLocalServices(
            this IServiceCollection services,
            Sport mode)
        {
            // Register document processing configuration
            services.AddSingleton(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                
                // Read from Azure App Configuration: SportsData.Producer:DocumentProcessing:EnableDependencyRequests
                var enableDependencyRequestsValue = config["SportsData.Producer:DocumentProcessing:EnableDependencyRequests"];
                var enableDependencyRequests = bool.TryParse(enableDependencyRequestsValue, out var parsed) 
                    ? parsed 
                    : false; // Default to false (safe mode: no reactive requests)
                
                return new DocumentProcessingConfig
                {
                    EnableDependencyRequests = enableDependencyRequests
                };
            });

            // Instant-analysis kill switch: read once at startup, like
            // DocumentProcessingConfig above.
            services.AddSingleton(sp =>
                Application.Competitions.InstantAnalysis.InstantAnalysisConfig.FromConfiguration(
                    sp.GetRequiredService<IConfiguration>()));

            services.AddHttpClient("RabbitMqManagement", (sp, client) =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                var baseUrl = config[CommonConfigKeys.RabbitMqManagementApiBaseUrl];
                if (!string.IsNullOrWhiteSpace(baseUrl))
                    client.BaseAddress = new Uri(baseUrl);
            });
            services.AddScoped<IValidator<ReprocessDeadLetterQueueCommand>, ReprocessDeadLetterQueueCommandValidator>();
            services.AddScoped<IReprocessDeadLetterQueueCommandHandler, ReprocessDeadLetterQueueCommandHandler>();

            services.AddSingleton<ProducerSqlQueryProvider>();

            services.AddScoped<IDataContextFactory, DataContextFactory>();

            services.AddDataPersistenceExternal();

            services.AddScoped<DocumentCreatedProcessor>();
            services.AddScoped<ICompetitorScoreUpdatedConsumerHandler, CompetitorScoreUpdatedConsumerHandler>();

            services.AddSingleton<IDocumentProcessorRegistry, DocumentProcessorRegistry>();
            services.Scan(scan => scan
                .FromAssemblyOf<IProcessDocuments>()
                .AddClasses(c => c.AssignableTo<IProcessDocuments>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            services.AddScoped<IDocumentProcessorFactory>(provider =>
            {
                // Sport-specific factory registration
                // The generic factory ensures the correct concrete DbContext type is passed to processors,
                // which enables the MassTransit outbox interceptor for transactional event publishing.
                
                return mode switch
                {
                    Sport.FootballNcaa or Sport.FootballNfl => new DocumentProcessorFactory<FootballDataContext>(
                        provider,
                        provider.GetRequiredService<ILogger<DocumentProcessorFactory<FootballDataContext>>>(),
                        provider.GetRequiredService<FootballDataContext>(),
                        provider.GetRequiredService<IDocumentProcessorRegistry>()),
                    
                    Sport.GolfPga => new DocumentProcessorFactory<GolfDataContext>(
                        provider,
                        provider.GetRequiredService<ILogger<DocumentProcessorFactory<GolfDataContext>>>(),
                        provider.GetRequiredService<GolfDataContext>(),
                        provider.GetRequiredService<IDocumentProcessorRegistry>()),

                    Sport.BaseballMlb => new DocumentProcessorFactory<BaseballDataContext>(
                        provider,
                        provider.GetRequiredService<ILogger<DocumentProcessorFactory<BaseballDataContext>>>(),
                        provider.GetRequiredService<BaseballDataContext>(),
                        provider.GetRequiredService<IDocumentProcessorRegistry>()),

                    _ => throw new NotSupportedException($"Sport mode '{mode}' is not supported for document processing")
                };
            });

            services.AddScoped<IImageProcessorFactory>(provider =>
            {
                // Sport-specific factory registration (same pattern as DocumentProcessorFactory)
                var appMode = provider.GetRequiredService<IAppMode>();
                var decoder = provider.GetRequiredService<IDecodeDocumentProvidersAndTypes>();
                
                return mode switch
                {
                    Sport.FootballNcaa or Sport.FootballNfl => new ImageProcessorFactory<FootballDataContext>(
                        appMode,
                        decoder,
                        provider,
                        provider.GetRequiredService<FootballDataContext>(),
                        provider.GetRequiredService<ILogger<ImageProcessorFactory<FootballDataContext>>>()),
                    
                    Sport.GolfPga => new ImageProcessorFactory<GolfDataContext>(
                        appMode,
                        decoder,
                        provider,
                        provider.GetRequiredService<GolfDataContext>(),
                        provider.GetRequiredService<ILogger<ImageProcessorFactory<GolfDataContext>>>()),

                    Sport.BaseballMlb => new ImageProcessorFactory<BaseballDataContext>(
                        appMode,
                        decoder,
                        provider,
                        provider.GetRequiredService<BaseballDataContext>(),
                        provider.GetRequiredService<ILogger<ImageProcessorFactory<BaseballDataContext>>>()),

                    _ => throw new NotSupportedException($"Sport mode '{mode}' is not supported for image processing")
                };
            });

            services.AddScoped<ImageRequestedProcessor>();
            services.AddScoped<ImageProcessedProcessor>();

            services.AddScoped<IProcessImageRequests, ImageRequestedProcessor>();
            services.AddScoped<IProcessProcessedImages, ImageProcessedProcessor>();

            services.AddScoped<IProvideBackgroundJobs, BackgroundJobProvider>();

            // ContestEnrichment is team-sport-only. Each sport has its own concrete
            // processor — football uses the play-based primary path, baseball uses
            // the canonical CompetitionCompetitorScore record. Hangfire resolves
            // the recurring trigger through IContestEnrichmentJob to avoid the
            // closed-generic type-resolution issue that previously bit ContestUpdateJob.
            switch (mode)
            {
                case Sport.FootballNcaa:
                case Sport.FootballNfl:
                    services.AddScoped<IEnrichContests, FootballContestEnrichmentProcessor>();
                    services.AddScoped<IContestEnrichmentJob, ContestEnrichmentJob<FootballDataContext>>();
                    services.AddScoped<IAuditContestEnrichment, ContestEnrichmentAuditProcessor<FootballDataContext>>();
                    services.AddScoped<IContestEnrichmentAuditJob, ContestEnrichmentAuditJob<FootballDataContext>>();
                    break;
                case Sport.BaseballMlb:
                    services.AddScoped<IEnrichContests, BaseballContestEnrichmentProcessor>();
                    services.AddScoped<IContestEnrichmentJob, ContestEnrichmentJob<BaseballDataContext>>();
                    services.AddScoped<IAuditContestEnrichment, ContestEnrichmentAuditProcessor<BaseballDataContext>>();
                    services.AddScoped<IContestEnrichmentAuditJob, ContestEnrichmentAuditJob<BaseballDataContext>>();
                    break;
            }

            // Closed over the CONCRETE context, never TeamSportDataContext. The
            // abstract registration is a second DbContext instance per scope
            // (AddScoped<TAbstract, TConcrete> is not a forward); the EF outbox
            // captures publishes into the AddDbContext instance, so a handler that
            // saves the abstract one silently loses every message. This handler
            // publishes FranchiseSeasonEnrichmentCompleted through the outbox and
            // had never delivered it (2026-09-23). Narrow by design: the abstract
            // registrations stay as they are for everything else.
            if (mode is Sport.BaseballMlb)
                services.AddScoped<IEnrichFranchiseSeasons, EnrichFranchiseSeasonHandler<BaseballDataContext>>();
            else
                services.AddScoped<IEnrichFranchiseSeasons, EnrichFranchiseSeasonHandler<FootballDataContext>>();
            services.AddScoped<FranchiseSeasonEnrichmentJob>();

            // ContestUpdate is team-sport-only (uses SeasonWeeks/Contests on TeamSportDataContext).
            // Golf has no team-style contests, so no registration is provided for Sport.GolfPga.
            // Register IContestUpdateJob (not the closed generic) so Hangfire can store and
            // re-resolve the recurring job by a stable, non-generic type name.
            switch (mode)
            {
                case Sport.FootballNcaa:
                case Sport.FootballNfl:
                    services.AddScoped<IUpdateContests, ContestUpdateProcessor<FootballDataContext>>();
                    services.AddScoped<IContestUpdateJob, ContestUpdateJob<FootballDataContext>>();
                    break;
                case Sport.BaseballMlb:
                    services.AddScoped<IUpdateContests, ContestUpdateProcessor<BaseballDataContext>>();
                    services.AddScoped<IContestUpdateJob, ContestUpdateJob<BaseballDataContext>>();
                    break;
            }

            // FinalizationReconcileJob: durable backstop that recovers stranded
            // CompetitionStream rows when the streamer fails to publish ContestCompleted
            // (KEDA scale-down mid-game, OOM, 5h MaxStreamDuration). Same closed-generic
            // pattern as ContestEnrichmentJob; see
            // docs/contest-finalization-reconcile-backstop.md. Football joined
            // 2026-08-06 alongside its Daemon Deployments (NFL preseason).
            switch (mode)
            {
                case Sport.BaseballMlb:
                    services.AddScoped<IFinalizationReconcileJob, FinalizationReconcileJob<BaseballDataContext>>();
                    break;
                case Sport.FootballNcaa:
                case Sport.FootballNfl:
                    services.AddScoped<IFinalizationReconcileJob, FinalizationReconcileJob<FootballDataContext>>();
                    break;
            }

            // SeasonWeek Commands
            services.AddScoped<IEnqueueSeasonWeekContestsUpdateCommandHandler, EnqueueSeasonWeekContestsUpdateCommandHandler>();

            // Competition Commands
            services.AddScoped<IEnqueueCompetitionMetricsCalculationCommandHandler, EnqueueCompetitionMetricsCalculationCommandHandler>();
            if (mode is Sport.FootballNcaa or Sport.FootballNfl)
            {
                // Drives are football-only and the handler depends on
                // FootballDataContext (which is only registered on football
                // pods). Same constraint as the metrics handlers below.
                services.AddScoped<IRefreshCompetitionDrivesCommandHandler, RefreshCompetitionDrivesCommandHandler>();
                services.AddScoped<ICalculateCompetitionMetricsCommandHandler, CalculateCompetitionMetricsCommandHandler>();
                services.AddScoped<IRefreshCompetitionMetricsCommandHandler, RefreshCompetitionMetricsCommandHandler>();
                // Drives diagnostic reads FootballCompetitionPlay.DriveId (FootballDataContext).
                services.AddScoped<IGetCompetitionsWithoutDrivesQueryHandler, GetCompetitionsWithoutDrivesQueryHandler>();
                // War Room team-game projection (FranchiseContestFact lives on FootballDataContext).
                services.AddScoped<Application.FranchiseContestFacts.Commands.ProjectContestFacts.IProjectContestFactsCommandHandler,
                    Application.FranchiseContestFacts.Commands.ProjectContestFacts.ProjectContestFactsCommandHandler>();
                services.AddScoped<Application.FranchiseContestFacts.Commands.RebuildSeasonFacts.IRebuildSeasonFactsCommandHandler,
                    Application.FranchiseContestFacts.Commands.RebuildSeasonFacts.RebuildSeasonFactsCommandHandler>();
                services.AddScoped<Application.FranchiseContestFacts.Queries.GetFranchiseSplits.IGetFranchiseSplitsQueryHandler,
                    Application.FranchiseContestFacts.Queries.GetFranchiseSplits.GetFranchiseSplitsQueryHandler>();
            }
            services.AddScoped<IRefreshCompetitionMediaCommandHandler, RefreshCompetitionMediaCommandHandler>();
            services.AddScoped<IEnqueueCompetitionMediaRefreshCommandHandler, EnqueueCompetitionMediaRefreshCommandHandler>();
            services.AddScoped<IRefreshAllCompetitionMediaCommandHandler, RefreshAllCompetitionMediaCommandHandler>();

            // Competition Queries (diagnostics; any sport — TeamSportDataContext only)
            services.AddScoped<IGetCompetitionsWithoutCompetitorsQueryHandler, GetCompetitionsWithoutCompetitorsQueryHandler>();
            services.AddScoped<ICompetitionDiagnosticsScope, CompetitionDiagnosticsScope>();
            services.AddScoped<IGetCompetitionsWithoutPlaysQueryHandler, GetCompetitionsWithoutPlaysQueryHandler>();
            services.AddScoped<IGetCompetitionsWithoutMetricsQueryHandler, GetCompetitionsWithoutMetricsQueryHandler>();

            // Athlete Queries
            services.AddScoped<IGetAthleteByIdQueryHandler, GetAthleteByIdQueryHandler>();
            services.AddScoped<IGetAthleteMatchupSummariesQueryHandler, GetAthleteMatchupSummariesQueryHandler>();
            services.AddScoped<IValidator<GetAthleteMatchupSummariesQuery>, GetAthleteMatchupSummariesQueryValidator>();
            services.AddScoped<Application.Athletes.Queries.GetAthleteStatlines.IGetAthleteStatlinesQueryHandler,
                Application.Athletes.Queries.GetAthleteStatlines.GetAthleteStatlinesQueryHandler>();
            services.AddScoped<IValidator<Application.Athletes.Queries.GetAthleteStatlines.GetAthleteStatlinesQuery>,
                Application.Athletes.Queries.GetAthleteStatlines.GetAthleteStatlinesQueryValidator>();
            services.AddScoped<Application.Athletes.Queries.GetAthleteSeasonLeaders.IGetAthleteSeasonLeadersQueryHandler,
                Application.Athletes.Queries.GetAthleteSeasonLeaders.GetAthleteSeasonLeadersQueryHandler>();
            services.AddScoped<IValidator<Application.Athletes.Queries.GetAthleteSeasonLeaders.GetAthleteSeasonLeadersQuery>,
                Application.Athletes.Queries.GetAthleteSeasonLeaders.GetAthleteSeasonLeadersQueryValidator>();
            services.AddScoped<IValidator<Application.FranchiseContestFacts.Queries.GetFranchiseSplits.GetFranchiseSplitsQuery>,
                Application.FranchiseContestFacts.Queries.GetFranchiseSplits.GetFranchiseSplitsQueryValidator>();

            // Athlete Commands
            services.AddScoped<IRequestAthleteSeasonStatisticsSourcingCommandHandler, RequestAthleteSeasonStatisticsSourcingCommandHandler>();
            services.AddScoped<FluentValidation.IValidator<RequestAthleteSeasonStatisticsSourcingCommand>, RequestAthleteSeasonStatisticsSourcingCommandValidator>();

            // FranchiseSeason Commands
            services.AddScoped<IEnqueueFranchiseSeasonMetricsGenerationCommandHandler, EnqueueFranchiseSeasonMetricsGenerationCommandHandler>();
            services.AddScoped<IRequestFranchiseSeasonSourcingCommandHandler, RequestFranchiseSeasonSourcingCommandHandler>();
            services.AddScoped<FluentValidation.IValidator<RequestFranchiseSeasonSourcingCommand>, RequestFranchiseSeasonSourcingCommandValidator>();
            services.AddScoped<IRequestConferenceMembershipSourcingCommandHandler, RequestConferenceMembershipSourcingCommandHandler>();
            services.AddScoped<FluentValidation.IValidator<RequestConferenceMembershipSourcingCommand>, RequestConferenceMembershipSourcingCommandValidator>();
            services.AddScoped<
                Application.FranchiseSeasons.Commands.RequestSingleFranchiseSeasonSourcing.IRequestSingleFranchiseSeasonSourcingCommandHandler,
                Application.FranchiseSeasons.Commands.RequestSingleFranchiseSeasonSourcing.RequestSingleFranchiseSeasonSourcingCommandHandler>();
            services.AddScoped<
                FluentValidation.IValidator<Application.FranchiseSeasons.Commands.RequestSingleFranchiseSeasonSourcing.RequestSingleFranchiseSeasonSourcingCommand>,
                Application.FranchiseSeasons.Commands.RequestSingleFranchiseSeasonSourcing.RequestSingleFranchiseSeasonSourcingCommandValidator>();
            services.AddScoped<IEnqueueFranchiseSeasonEnrichmentCommandHandler, EnqueueFranchiseSeasonEnrichmentCommandHandler>();
            services.AddScoped<
                Application.FranchiseSeasons.Commands.EnqueueSingleFranchiseSeasonEnrichment.IEnqueueSingleFranchiseSeasonEnrichmentCommandHandler,
                Application.FranchiseSeasons.Commands.EnqueueSingleFranchiseSeasonEnrichment.EnqueueSingleFranchiseSeasonEnrichmentCommandHandler>();
            if (mode is Sport.FootballNcaa or Sport.FootballNfl)
            {
                // CalculateFranchiseSeasonMetricsCommandHandler depends on FootballDataContext.
                services.AddScoped<ICalculateFranchiseSeasonMetricsCommandHandler, CalculateFranchiseSeasonMetricsCommandHandler>();
            }

            // FranchiseSeason Command Validators
            services.AddScoped<FluentValidation.IValidator<EnqueueFranchiseSeasonEnrichmentCommand>, EnqueueFranchiseSeasonEnrichmentCommandValidator>();
            services.AddScoped<
                FluentValidation.IValidator<Application.FranchiseSeasons.Commands.EnqueueSingleFranchiseSeasonEnrichment.EnqueueSingleFranchiseSeasonEnrichmentCommand>,
                Application.FranchiseSeasons.Commands.EnqueueSingleFranchiseSeasonEnrichment.EnqueueSingleFranchiseSeasonEnrichmentCommandValidator>();

            // Franchise Queries
            services.AddScoped<IGetAllFranchisesQueryHandler, GetAllFranchisesQueryHandler>();
            services.AddScoped<IGetFranchiseByIdQueryHandler, GetFranchiseByIdQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonsQueryHandler, GetFranchiseSeasonsQueryHandler>();
            services.AddScoped<IGetSeasonContestsQueryHandler, GetSeasonContestsQueryHandler>();
            services.AddScoped<IGetTeamCardQueryHandler, GetTeamCardQueryHandler>();
            services.AddScoped<IGetTeamFinalizedGamesQueryHandler, GetTeamFinalizedGamesQueryHandler>();
            services.AddScoped<IGetTeamRosterQueryHandler, GetTeamRosterQueryHandler>();
            services.AddScoped<IGetFranchiseLogosQueryHandler, GetFranchiseLogosQueryHandler>();
            services.AddScoped<IUpdateLogoDarkBgCommandHandler, UpdateLogoDarkBgCommandHandler>();

            // FranchiseSeason Queries
            services.AddScoped<IGetFranchiseSeasonByIdQueryHandler, GetFranchiseSeasonByIdQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonMetricsByIdQueryHandler, GetFranchiseSeasonMetricsByIdQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonMetricsBySeasonYearQueryHandler, GetFranchiseSeasonMetricsBySeasonYearQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonStatisticsQueryHandler, GetFranchiseSeasonStatisticsQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonPreviewStatsQueryHandler, GetFranchiseSeasonPreviewStatsQueryHandler>();
            services.AddScoped<IGetFranchiseSeasonCompetitionResultsQueryHandler, GetFranchiseSeasonCompetitionResultsQueryHandler>();

            // Contest Commands
            services.AddScoped<IFinalizeContestsBySeasonYearHandler, FinalizeContestsBySeasonYearHandler>();
            services.AddScoped<IRefreshContestsBySeasonYearHandler, RefreshContestsBySeasonYearHandler>();
            services.AddScoped<IReenrichContestHandler, ReenrichContestHandler>();

            // Contest Command Validators
            services.AddScoped<FluentValidation.IValidator<FinalizeContestsBySeasonYearCommand>, FinalizeContestsBySeasonYearCommandValidator>();
            services.AddScoped<FluentValidation.IValidator<RefreshContestsBySeasonYearCommand>, RefreshContestsBySeasonYearCommandValidator>();
            services.AddScoped<FluentValidation.IValidator<ReenrichContestCommand>, ReenrichContestCommandValidator>();

            // Contest Queries
            services.AddScoped<IGetContestByIdQueryHandler, GetContestByIdQueryHandler>();
            services.AddScoped<IGetContestOverviewQueryHandler, GetContestOverviewQueryHandler>();
            services.AddScoped<IGetContestPlayLogQueryHandler, GetContestPlayLogQueryHandler>();

            // Contest Query Validators
            services.AddScoped<FluentValidation.IValidator<GetContestOverviewQuery>, GetContestOverviewQueryValidator>();
            services.AddScoped<FluentValidation.IValidator<GetContestPlayLogQuery>, GetContestPlayLogQueryValidator>();
            services.AddScoped<
                FluentValidation.IValidator<Application.Contests.Queries.GetGameDates.GetGameDatesQuery>,
                Application.Contests.Queries.GetGameDates.GetGameDatesQueryValidator>();

            services.AddScoped<IGetFbsGroupSeasonIdsQueryHandler, GetFbsGroupSeasonIdsQueryHandler>();
            services.AddScoped<ILogoSelectionService, LogoSelectionService>();

            if (mode is Sport.FootballNcaa or Sport.FootballNfl)
            {
                // Depend on FootballDataContext.
                services.AddScoped<IFootballContestReplayService, FootballContestReplayService>();
                services.AddScoped<ICompetitionBroadcastingJob, FootballCompetitionStreamer>();
                services.AddScoped<CompetitionStreamScheduler>();
                services.AddScoped<IContestStartTimeUpdatedConsumerHandler, ContestStartTimeUpdatedConsumerHandler>();
                services.AddScoped<FootballCompetitionMetricsAuditJob>();
                services.AddScoped<Application.Competitions.InstantAnalysis.IFootballPlayCompletedConsumerHandler,
                    Application.Competitions.InstantAnalysis.FootballPlayCompletedConsumerHandler>();
                services.AddScoped<Application.Competitions.InstantAnalysis.IPlayAnalyser,
                    Application.Competitions.InstantAnalysis.PlayAnalyser>();
                services.AddScoped<Application.Competitions.InstantAnalysis.Lab.IRunPlayAnalysisLabCommandHandler,
                    Application.Competitions.InstantAnalysis.Lab.RunPlayAnalysisLabCommandHandler>();
                services.AddScoped<Application.Competitions.InstantAnalysis.Lab.IGetPlayAnalysisRunsQueryHandler,
                    Application.Competitions.InstantAnalysis.Lab.GetPlayAnalysisRunsQueryHandler>();
                services.AddScoped<Application.Competitions.InstantAnalysis.Lab.IGetPlayAnalysisRunQueryHandler,
                    Application.Competitions.InstantAnalysis.Lab.GetPlayAnalysisRunQueryHandler>();
                services.AddScoped<Application.Competitions.InstantAnalysis.Lab.IRatePlayAnalysisCommandHandler,
                    Application.Competitions.InstantAnalysis.Lab.RatePlayAnalysisCommandHandler>();
            }

            if (mode is Sport.BaseballMlb)
            {
                // Depend on BaseballDataContext.
                services.AddScoped<IBaseballContestReplayService, BaseballContestReplayService>();
                services.AddScoped<ICompetitionBroadcastingJob, BaseballCompetitionStreamer>();
                services.AddScoped<CompetitionStreamScheduler>();
                services.AddScoped<IContestStartTimeUpdatedConsumerHandler, ContestStartTimeUpdatedConsumerHandler>();
            }

            // Season Queries
            services.AddScoped<IGetCurrentSeasonQueryHandler, GetCurrentSeasonQueryHandler>();
            services.AddScoped<IGetSeasonOverviewQueryHandler, GetSeasonOverviewQueryHandler>();
            services.AddScoped<IGetCfpBracketQueryHandler, GetCfpBracketQueryHandler>();
            services.AddScoped<IGetCurrentSeasonWeekQueryHandler, GetCurrentSeasonWeekQueryHandler>();
            services.AddScoped<IGetCurrentAndLastSeasonWeeksQueryHandler, GetCurrentAndLastSeasonWeeksQueryHandler>();
            services.AddScoped<IGetCompletedSeasonWeeksQueryHandler, GetCompletedSeasonWeeksQueryHandler>();
            services.AddScoped<IGetSeasonWeeksByDateRangeQueryHandler, GetSeasonWeeksByDateRangeQueryHandler>();

            // Contest Matchup Queries
            services.AddScoped<IGetMatchupsForCurrentWeekQueryHandler, GetMatchupsForCurrentWeekQueryHandler>();
            services.AddScoped<IGetMatchupsForSeasonWeekQueryHandler, GetMatchupsForSeasonWeekQueryHandler>();
            services.AddScoped<IValidator<Application.Contests.Queries.Matchups.GetMatchupsForSeasonWeek.GetMatchupsForSeasonWeekQuery>,
                Application.Contests.Queries.Matchups.GetMatchupsForSeasonWeek.GetMatchupsForSeasonWeekQueryValidator>();
            services.AddScoped<Application.Contests.Queries.Matchups.GetMatchupsBySeasonWeekId.IGetMatchupsBySeasonWeekIdQueryHandler,
                Application.Contests.Queries.Matchups.GetMatchupsBySeasonWeekId.GetMatchupsBySeasonWeekIdQueryHandler>();
            services.AddScoped<IValidator<Application.Contests.Queries.Matchups.GetMatchupsBySeasonWeekId.GetMatchupsBySeasonWeekIdQuery>,
                Application.Contests.Queries.Matchups.GetMatchupsBySeasonWeekId.GetMatchupsBySeasonWeekIdQueryValidator>();
            services.AddScoped<IGetMatchupByContestIdQueryHandler, GetMatchupByContestIdQueryHandler>();
            services.AddScoped<
                Application.Contests.Queries.GetGameDates.IGetGameDatesQueryHandler,
                Application.Contests.Queries.GetGameDates.GetGameDatesQueryHandler>();
            services.AddScoped<IGetMatchupsByContestIdsQueryHandler, GetMatchupsByContestIdsQueryHandler>();
            services.AddScoped<IGetEnteringRecordsByContestIdsQueryHandler, GetEnteringRecordsByContestIdsQueryHandler>();
            services.AddScoped<IValidator<GetEnteringRecordsByContestIdsQuery>, GetEnteringRecordsByContestIdsQueryValidator>();
            services.AddScoped<
                Application.Contests.Queries.GetOddsPricingByContestId.IGetOddsPricingByContestIdQueryHandler,
                Application.Contests.Queries.GetOddsPricingByContestId.GetOddsPricingByContestIdQueryHandler>();
            services.AddScoped<
                IValidator<Application.Contests.Queries.GetOddsPricingByContestId.GetOddsPricingByContestIdQuery>,
                Application.Contests.Queries.GetOddsPricingByContestId.GetOddsPricingByContestIdQueryValidator>();
            services.AddScoped<IGetMatchupForPreviewQueryHandler, GetMatchupForPreviewQueryHandler>();
            services.AddScoped<Application.Contests.Queries.Matchups.GetContestPreviewHistory.IGetContestPreviewHistoryQueryHandler,
                Application.Contests.Queries.Matchups.GetContestPreviewHistory.GetContestPreviewHistoryQueryHandler>();
            services.AddScoped<IValidator<Application.Contests.Queries.Matchups.GetContestPreviewHistory.GetContestPreviewHistoryQuery>,
                Application.Contests.Queries.Matchups.GetContestPreviewHistory.GetContestPreviewHistoryQueryValidator>();
            services.AddScoped<Application.Contests.Queries.Matchups.GetContestPreviewHistory.IContestPreviewHistoryCache,
                Application.Contests.Queries.Matchups.GetContestPreviewHistory.ContestPreviewHistoryCache>();
            // ATS bucket-band policy (rung ladder + distance guard) —
            // operator-tunable via AppConfig without a deploy. Singleton:
            // read once at startup, same as DocumentProcessingConfig above.
            services.AddSingleton(sp =>
            {
                var config = sp.GetRequiredService<IConfiguration>();
                return Application.Contests.Queries.Matchups.GetContestPreviewHistory
                    .SpreadContextConfig.FromConfiguration(config);
            });
            // Enqueued by interface from the odds processor, so the registration is
            // required — Hangfire resolves the job type out of the container.
            services.AddScoped<Application.Contests.Queries.Matchups.GetContestPreviewHistory.IRegenerateContestPreviewHistoryJob,
                Application.Contests.Queries.Matchups.GetContestPreviewHistory.RegenerateContestPreviewHistoryJob>();
            services.AddScoped<IGetMatchupResultQueryHandler, GetMatchupResultQueryHandler>();
            services.AddScoped<IGetContestResultsByContestIdsQueryHandler, GetContestResultsByContestIdsQueryHandler>();
            services.AddScoped<IGetFinalizedContestIdsQueryHandler, GetFinalizedContestIdsQueryHandler>();
            services.AddScoped<IGetCompletedFbsContestIdsQueryHandler, GetCompletedFbsContestIdsQueryHandler>();

            // FranchiseSeasonRanking Queries
            services.AddScoped<IGetCurrentPollsQueryHandler, GetCurrentPollsQueryHandler>();
            services.AddScoped<IGetPollBySeasonWeekIdQueryHandler, GetPollBySeasonWeekIdQueryHandler>();
            services.AddScoped<IGetRankingsByPollByWeekQueryHandler, GetRankingsByPollByWeekQueryHandler>();

            // GroupSeason Queries
            services.AddScoped<SportsData.Producer.Application.GroupSeasons.Queries.GetConferenceNamesAndSlugs.IGetConferenceNamesAndSlugsQueryHandler, SportsData.Producer.Application.GroupSeasons.Queries.GetConferenceNamesAndSlugs.GetConferenceNamesAndSlugsQueryHandler>();
            services.AddScoped<IGetConferenceIdsBySlugsQueryHandler, GetConferenceIdsBySlugsQueryHandler>();

            // Venue Commands
            services.AddScoped<IGeocodeVenueCommandHandler, GeocodeVenueCommandHandler>();

            // Venue Queries
            services.AddScoped<IGetAllVenuesQueryHandler, GetAllVenuesQueryHandler>();
            services.AddScoped<IGetVenueByIdentifierQueryHandler, GetVenueByIdQueryHandler>();

            services.AddScoped<VenueGeoCodeJob>();
            services.AddScoped<IGeocodingService, GeoCodingService>();
            services.AddSingleton<IGeoTimeZoneResolver, GeoTimeZoneResolver>();

            return services;
        }

        public static IServiceProvider ConfigureHangfireJobs(
            this IServiceProvider services,
            Sport mode)
        {
            var serviceScope = services.CreateScope();

            var recurringJobManager = serviceScope.ServiceProvider
                .GetRequiredService<IRecurringJobManager>();

            if (mode is Sport.FootballNcaa or Sport.FootballNfl or Sport.BaseballMlb)
            {
                recurringJobManager.AddOrUpdate<IContestEnrichmentJob>(
                    "ContestEnrichmentJob",
                    job => job.ExecuteAsync(),
                    Cron.Weekly);

                // Every 6 hours (was nightly 06:00): a corrupted weekend
                // finalization batch (2026-08-30: 14 inverted winners) must
                // heal within hours — a Thursday-night mistake poisons
                // Friday's preview payloads. The sweep enqueues cheap
                // single-row read jobs on the DEFAULT queue, so live-window
                // work on 00-live always drains first (the #709 priority
                // split is what makes the in-window firings safe).
                recurringJobManager.AddOrUpdate<IContestEnrichmentAuditJob>(
                    "ContestEnrichmentAuditJob",
                    job => job.ExecuteAsync(),
                    "0 */6 * * *");
            }

            if (mode is Sport.FootballNcaa or Sport.FootballNfl or Sport.BaseballMlb)
            {
                recurringJobManager.AddOrUpdate<IContestUpdateJob>(
                    "ContestUpdateJob",
                    job => job.ExecuteAsync(),
                    Cron.Daily);
            }

            if (mode is Sport.FootballNcaa or Sport.FootballNfl)
            {
                // Daily (was Sunday only): the audit now also recomputes games
                // whose rows were written before their plays arrived, and those
                // plays land Sunday afternoon for Saturday games - a weekly run
                // left them at zero for the whole week, past preview generation.
                recurringJobManager.AddOrUpdate<FootballCompetitionMetricsAuditJob>(
                    nameof(FootballCompetitionMetricsAuditJob),
                    job => job.ExecuteAsync(),
                    "0 7 * * *"); // daily at 07:00 UTC

                // Hourly (was weekly): with the league-contest filter the
                // sweep is cheap and idempotent, and hourly runs mean a
                // league created mid-week gets its games' streams within
                // the hour instead of waiting for Sunday. The
                // matchups-generated event path (immediate scheduling) is
                // the planned follow-up.
                recurringJobManager.AddOrUpdate<CompetitionStreamScheduler>(
                    nameof(CompetitionStreamScheduler),
                    job => job.Execute(),
                    Cron.Hourly());
            }

            if (mode is Sport.BaseballMlb)
            {
                // Hourly (was daily): same rationale as football — the
                // league-contest filter makes each run cheap, and new
                // leagues get streams within the hour.
                recurringJobManager.AddOrUpdate<CompetitionStreamScheduler>(
                    nameof(CompetitionStreamScheduler),
                    job => job.Execute(),
                    Cron.Hourly());
            }

            if (mode is Sport.FootballNcaa or Sport.FootballNfl or Sport.BaseballMlb)
            {
                // FinalizationReconcileJob — durable backstop. Every 15 minutes
                // it sweeps for CompetitionStream rows whose streamer process
                // died before publishing ContestCompleted, re-checks ESPN status,
                // and publishes the finalization events if the game is now FINAL.
                // [Queue("daemon")] on IFinalizationReconcileJob.ExecuteAsync
                // routes the trigger to the daemon queue. Football joined
                // 2026-08-06 alongside its Daemon Deployments (each sport's
                // Producer has its own Hangfire storage, so the shared job id
                // cannot collide across sports).
                recurringJobManager.AddOrUpdate<IFinalizationReconcileJob>(
                    "FinalizationReconcileJob",
                    job => job.ExecuteAsync(CancellationToken.None),
                    "*/15 * * * *"); // Every 15 minutes
            }

            // Sunday 10:00 UTC, not Cron.Weekly (Sun 00:00 UTC = Saturday
            // evening ET, mid-slate): the run must land after the NCAA
            // Saturday slate finalizes so season statistics include it, and
            // the athlete-statistics fan-out (~45k docs) must not compete
            // with live games for the ESPN rate budget.
            recurringJobManager.AddOrUpdate<FranchiseSeasonEnrichmentJob>(
                nameof(FranchiseSeasonEnrichmentJob),
                job => job.ExecuteAsync(),
                "0 10 * * 0");

            recurringJobManager.AddOrUpdate<VenueGeoCodeJob>(
                nameof(VenueGeoCodeJob),
                job => job.ExecuteAsync(),
                "0 7 * * 0"); // Sunday at 07:00 UTC

            return services;
        }
    }
}
