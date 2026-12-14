using Microsoft.EntityFrameworkCore;

using SportsData.Core.Common;
using SportsData.Core.Common.Hashing;
using SportsData.Core.Eventing;
using SportsData.Core.Extensions;
using SportsData.Core.Infrastructure.DataSources.Espn.Dtos.Common;
using SportsData.Core.Infrastructure.Refs;
using SportsData.Producer.Application.Documents.Processors.Commands;
using SportsData.Producer.Infrastructure.Data.Common;
using SportsData.Producer.Infrastructure.Data.Entities;

namespace SportsData.Producer.Application.Documents.Processors.Providers.Espn.Common;

public abstract class EventCompetitionDocumentProcessorBase<TDataContext> : DocumentProcessorBase<TDataContext>
    where TDataContext : TeamSportDataContext
{
    protected EventCompetitionDocumentProcessorBase(
        ILogger logger,
        TDataContext dataContext,
        IEventBus publishEndpoint,
        IGenerateExternalRefIdentities externalRefIdentityGenerator,
        IGenerateResourceRefs refs)
        : base(logger, dataContext, publishEndpoint, externalRefIdentityGenerator, refs) { }

    protected abstract CompetitionBase CreateEntity(
        EspnEventCompetitionDtoBase dto,
        IGenerateExternalRefIdentities identityGenerator,
        Guid contestId,
        Guid correlationId);

    protected virtual EspnEventCompetitionDtoBase? DeserializeDto(string document)
        => document.FromJson<EspnEventCompetitionDtoBase>();

    protected override async Task ProcessInternal(ProcessDocumentCommand command)
    {
        var externalDto = DeserializeDto(command.Document);

        if (externalDto is null)
        {
            _logger.LogError("Failed to deserialize EspnEventCompetitionDtoBase.");
            return;
        }

        if (string.IsNullOrEmpty(externalDto.Ref?.ToString()))
        {
            _logger.LogError("EspnEventCompetitionDtoBase Ref is null.");
            return;
        }

        if (string.IsNullOrEmpty(command.ParentId))
        {
            _logger.LogError("ParentId not provided. Cannot process competition for null ContestId.");
            return;
        }

        if (!Guid.TryParse(command.ParentId, out var contestId))
        {
            _logger.LogError("Invalid ParentId format for ContestId. Cannot parse to Guid.");
            return;
        }

        if (!command.SeasonYear.HasValue)
        {
            _logger.LogError("Command missing SeasonYear.");
            return;
        }

        var contest = await _dataContext.Contests
            .FirstOrDefaultAsync(c => c.Id == contestId);

        if (contest is null)
        {
            _logger.LogError("Contest not found. ContestId={ContestId}", contestId);
            throw new InvalidOperationException($"Contest with ID {contestId} not found.");
        }

        // NOTE: Do NOT Include Competitors / Competitor ExternalIds here. Nothing in
        // ProcessUpdate, ProcessChildDocuments, or ProcessCompetitors reads from the
        // loaded entity's Competitors — they all use externalDto.Competitors. Loading
        // those navigations into the change tracker triggers EF's optimistic concurrency
        // check on rows this processor never modifies, causing false-positive
        // DbUpdateConcurrencyExceptions when EventCompetitionCompetitorRecordDocumentProcessor
        // (or any sibling) bumps a CompetitionCompetitor row in parallel — which in turn
        // kills the child-document cascade (e.g. EventCompetitionPlay sourcing).
        var entity = await _dataContext.Competitions
            .FirstOrDefaultAsync(x =>
                x.ExternalIds.Any(z => z.SourceUrlHash == command.UrlHash &&
                                       z.Provider == command.SourceDataProvider));

        // ESPN references source providers by id on up to five facets; Competition
        // has an FK per facet to CompetitionSource. The seed covers only ids 1/2/4,
        // so upsert any referenced id from the DTO before the competition (and its
        // *SourceId FKs) is saved.
        await EnsureCompetitionSourcesAsync(externalDto, command.CorrelationId);

        if (entity is null)
        {
            _logger.LogInformation("Processing new Competition entity. Ref={Ref}", externalDto.Ref);
            await ProcessNewEntity(command, externalDto, command.SeasonYear.Value, contestId);
        }
        else
        {
            _logger.LogInformation("Processing Competition update. CompetitionId={CompetitionId}, Ref={Ref}", entity.Id, externalDto.Ref);
            await ProcessUpdate(command, externalDto, entity);
        }
    }

    /// <summary>
    /// Ensures a <see cref="CompetitionSource"/> row exists for every source id ESPN
    /// references on this competition (game / boxscore / linescore / playbyplay / stats).
    /// The lookup is seeded with only ids 1/2/4, but ESPN ships others (e.g. 3), which
    /// would violate <c>FK_Competition_CompetitionSource_*SourceId</c> when the
    /// competition saves. Rather than chase the seed, upsert the referenced sources from
    /// the DTO itself — it carries id + description + state — so any id ESPN publishes
    /// gets a row with its real labels. Mirrors <c>ParseSourceId</c>: only ids &gt; 0 map
    /// to an FK (id 0/absent means "facet not sourced" → null FK, nothing to ensure).
    /// </summary>
    private async Task EnsureCompetitionSourcesAsync(
        EspnEventCompetitionDtoBase dto,
        Guid correlationId)
    {
        // Distinct positive ids across the five facets, keeping the first
        // description/state seen for each id.
        var wanted = new Dictionary<int, (string? Description, string? State)>();

        void Consider(string? id, string? description, string? state)
        {
            if (int.TryParse(id, out var n) && n > 0 && !wanted.ContainsKey(n))
                wanted[n] = (description, state);
        }

        Consider(dto.GameSource?.Id, dto.GameSource?.Description, dto.GameSource?.State);
        Consider(dto.BoxscoreSource?.Id, dto.BoxscoreSource?.Description, dto.BoxscoreSource?.State);
        Consider(dto.LinescoreSource?.Id, dto.LinescoreSource?.Description, dto.LinescoreSource?.State);
        Consider(dto.PlayByPlaySource?.Id, dto.PlayByPlaySource?.Description, dto.PlayByPlaySource?.State);
        Consider(dto.StatsSource?.Id, dto.StatsSource?.Description, dto.StatsSource?.State);

        if (wanted.Count == 0)
            return;

        var existingIds = await _dataContext.Set<CompetitionSource>()
            .AsNoTracking()
            .Where(s => wanted.Keys.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync();

        var missing = wanted.Keys.Except(existingIds).ToList();
        if (missing.Count == 0)
            return;

        // Insert each missing source independently. A concurrently-processed
        // competition can insert one of these ids between our existence check and
        // save; a single batched SaveChanges would let that one unique violation roll
        // back the whole batch and strand the OTHER still-missing ids — re-triggering
        // the FK violation on the competition save. Per-id saves isolate the race: the
        // colliding id is benign (its row now exists), the rest still persist.
        var inserted = new List<int>();
        foreach (var id in missing)
        {
            var (description, state) = wanted[id];
            var row = new CompetitionSource
            {
                Id = id,
                Description = Clamp(description, $"espn source {id}"),
                State = Clamp(state, "unknown"),
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = correlationId
            };
            _dataContext.Set<CompetitionSource>().Add(row);

            try
            {
                await _dataContext.SaveChangesAsync();
                inserted.Add(id);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueConstraintViolation())
            {
                // Raced with another competition inserting this id — the row now
                // exists. Detach our duplicate and continue with the remaining ids.
                _dataContext.Entry(row).State = EntityState.Detached;
                _logger.LogDebug("CompetitionSource {Id} upsert raced; row already present.", id);
            }
        }

        if (inserted.Count > 0)
        {
            _logger.LogInformation(
                "Upserted {Count} missing CompetitionSource row(s) from ESPN doc. Ids={Ids}",
                inserted.Count, string.Join(",", inserted));
        }
    }

    // CompetitionSource.Description / State are required and capped at 75 chars
    // (HasMaxLength(75)); fall back to a synthetic label when ESPN omits the field.
    private static string Clamp(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Length <= 75 ? value : value[..75];
    }

    private async Task ProcessNewEntity(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase externalDto,
        int seasonYear,
        Guid contestId)
    {
        _logger.LogInformation("Creating new Competition. ContestId={ContestId}", contestId);

        var competition = CreateEntity(externalDto, _externalRefIdentityGenerator, contestId, command.CorrelationId);

        await AddVenue(command, externalDto, competition);

        ProcessNotes(command, externalDto, competition);
        ProcessLinks(command, externalDto, competition);

        await _dataContext.Competitions.AddAsync(competition);
        await _dataContext.SaveChangesAsync();

        _logger.LogInformation("Competition created. CompetitionId={CompetitionId}", competition.Id);

        await ProcessChildDocuments(command, externalDto, competition, isNew: true);
    }

    private async Task AddVenue(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        var venue = externalDto.Venue;

        if (venue?.Ref is null)
        {
            _logger.LogDebug("No venue information provided in the competition document.");
            return;
        }

        var venueId = await _dataContext.ResolveIdAsync<
            Venue, VenueExternalId>(
            venue,
            command.SourceDataProvider,
            () => _dataContext.Venues,
            externalIdsNav: "ExternalIds",
            key: v => v.Id);

        if (venueId != null)
        {
            competition.VenueId = venueId.Value;
        }
        else
        {
            var venueHash = HashProvider.GenerateHashFromUri(venue.Ref);
            _logger.LogWarning("Venue not found, publishing sourcing request. VenueHash={VenueHash}", venueHash);

            await PublishChildDocumentRequest<string?>(
                command,
                venue,
                parentId: null,
                DocumentType.Venue);
        }
    }

    private async Task ProcessUpdate(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase dto,
        CompetitionBase competition)
    {
        var updatedEntity = CreateEntity(dto, _externalRefIdentityGenerator, competition.ContestId, command.CorrelationId);

        var originalDate = competition.Date;

        var originalCreatedBy = competition.CreatedBy;
        var originalCreatedUtc = competition.CreatedUtc;

        _dataContext.Entry(competition).CurrentValues.SetValues(updatedEntity);

        competition.CreatedBy = originalCreatedBy;
        competition.CreatedUtc = originalCreatedUtc;

        if (_dataContext.Entry(competition).State == EntityState.Modified)
        {
            var changedProperties = _dataContext.Entry(competition)
                .Properties
                .Where(p => p.IsModified)
                .Select(p => $"{p.Metadata.Name}: {p.OriginalValue} -> {p.CurrentValue}")
                .ToList();

            _logger.LogInformation(
                "Updating Competition. CompetitionId={CompetitionId}, ChangedProperties={Changes}",
                competition.Id,
                string.Join(", ", changedProperties));

            // Note: ContestStartTimeUpdated is published by EventDocumentProcessorBase
            // (the Contest-owning processor). ESPN updates Event and EventCompetition
            // in lockstep on a time change, so the Event-side publish covers this
            // path. Keeping the date-change log here for diagnostic continuity —
            // it confirms the EventCompetition cascade observed the same change.
            if (competition.Date != originalDate)
            {
                _logger.LogInformation(
                    "Competition date changed. OldDate={OldDate}, NewDate={NewDate}",
                    originalDate,
                    competition.Date);
            }

            competition.ModifiedUtc = DateTime.UtcNow;
            competition.ModifiedBy = command.CorrelationId;

            // NOTE: SaveChanges is intentionally deferred. ProcessChildDocuments below
            // calls SaveChangesAsync at its tail, which commits this entity update AND
            // flushes the bus-outbox publishes captured by the child PublishChildDocumentRequest
            // calls in a single transaction. Saving here would (a) duplicate the commit
            // and (b) on concurrency conflict, throw before the cascade ever publishes —
            // killing all downstream sourcing (e.g. EventCompetitionPlay).
            _logger.LogInformation(
                "Competition update staged. CompetitionId={CompetitionId}, PropertyCount={PropertyCount}",
                competition.Id,
                changedProperties.Count);
        }
        else
        {
            _logger.LogInformation("No property changes detected. CompetitionId={CompetitionId}", competition.Id);
        }

        // Notes are a navigation collection; CurrentValues.SetValues above
        // copies scalar properties only, so additions to the ESPN document's
        // notes array (e.g. "Inclement Weather - Makeup date July 23rd" when
        // a rain-delayed game gets postponed) were never persisted on the
        // update path. Process them independently — happens whether or not
        // any scalar property changed, since a status-driven note add does
        // not require any scalar to shift.
        await ProcessNotesOnUpdate(dto, competition);

        // Same bug class as Notes — Links is a navigation collection, so
        // ESPN's link additions (e.g. boxscore, gamecast becoming
        // available post-game) used to be silently dropped on the update
        // path. Same dedupe-aware add pattern.
        await ProcessLinksOnUpdate(dto, competition);

        await ProcessChildDocuments(command, dto, competition, isNew: false);
    }

    private async Task ProcessChildDocuments(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase dto,
        CompetitionBase competition,
        bool isNew)
    {
        _logger.LogInformation("Processing child documents for Competition. CompetitionId={CompId}, IsNew={IsNew}", competition.Id, isNew);

        // Sport-specific inline-data extraction (e.g. MLB series state). Runs
        // before child-doc spawning so series writes share the tail
        // SaveChangesAsync transaction with the competition update and any
        // outbox publishes. Concerns are kept separate from
        // ProcessSportSpecificChildDocuments, which spawns child documents.
        await ProcessSportSpecificCompetitionData(command, dto, competition, isNew);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionOdds, command))
            await PublishChildDocumentRequest(command, dto.Odds, competition.Id, DocumentType.EventCompetitionOdds);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionStatus, command))
            await PublishChildDocumentRequest(command, dto.Status, competition.Id, DocumentType.EventCompetitionStatus);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionSituation, command))
            await PublishChildDocumentRequest(command, dto.Situation, competition.Id, DocumentType.EventCompetitionSituation);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionBroadcast, command))
            await PublishChildDocumentRequest(command, dto.Broadcasts, competition.Id, DocumentType.EventCompetitionBroadcast);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionPlay, command))
            await PublishChildDocumentRequest(command, dto.Details, competition.Id, DocumentType.EventCompetitionPlay);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionLeaders, command))
            await PublishChildDocumentRequest(command, dto.Leaders, competition.Id, DocumentType.EventCompetitionLeaders);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionPrediction, command))
            await PublishChildDocumentRequest(command, dto.Predictor, competition.Id, DocumentType.EventCompetitionPrediction);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionProbability, command))
            await PublishChildDocumentRequest(command, dto.Probabilities, competition.Id, DocumentType.EventCompetitionProbability);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionPowerIndex, command))
            await PublishChildDocumentRequest(command, dto.PowerIndexes, competition.Id, DocumentType.EventCompetitionPowerIndex);

        await ProcessSportSpecificChildDocuments(command, dto, competition, isNew);

        if (isNew || ShouldSpawn(DocumentType.EventCompetitionCompetitor, command))
            await ProcessCompetitors(command, dto, competition);

        await _dataContext.SaveChangesAsync();

        _logger.LogInformation("Completed processing child documents for Competition. CompetitionId={CompId}", competition.Id);
    }

    protected virtual Task ProcessSportSpecificChildDocuments(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase dto,
        CompetitionBase competition,
        bool isNew) => Task.CompletedTask;

    /// <summary>
    /// Sport-specific inline-data extraction hook. Override to read fields
    /// that ESPN ships inline on the competition payload (no separate $ref)
    /// and persist them as canonical state. Examples: MLB series, future
    /// NBA/NHL series state. Called before child-document spawning so any
    /// writes share the tail SaveChangesAsync transaction.
    /// </summary>
    protected virtual Task ProcessSportSpecificCompetitionData(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase dto,
        CompetitionBase competition,
        bool isNew) => Task.CompletedTask;

    private async Task ProcessCompetitors(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        _logger.LogInformation("Requesting {Count} competitors. CompetitionId={CompId}",
            externalDto.Competitors.Count,
            competition.Id);

        foreach (var competitorDto in externalDto.Competitors)
        {
            if (competitorDto?.Ref is null)
            {
                _logger.LogWarning("Competitor reference is null, skipping.");
                continue;
            }

            _logger.LogDebug("Requesting competitor. CompetitionId={CompId}, CompetitorRef={Ref}",
                competition.Id,
                competitorDto.Ref);

            await PublishChildDocumentRequest(
                command,
                competitorDto,
                competition.Id.ToString(),
                DocumentType.EventCompetitionCompetitor);
        }
    }

    private static void ProcessNotes(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        if (!externalDto.Notes.Any())
        {
            return;
        }

        foreach (var note in externalDto.Notes)
        {
            var newNote = new CompetitionNote
            {
                Type = note.Type,
                Headline = note.Headline,
                CompetitionId = competition.Id
            };
            competition.Notes.Add(newNote);
        }
    }

    /// <summary>
    /// Sync variant of <see cref="ProcessNotes"/> for the update path: the
    /// persisted notes are made to match ESPN's current notes array. The
    /// tracked competition arrives without its Notes navigation populated
    /// (per the no-Include rule documented at ProcessInternal), so we query
    /// the persisted rows directly, insert the notes that aren't there yet
    /// and remove the ones ESPN no longer publishes.
    ///
    /// <para>
    /// Natural identity is (Type, Headline) — the DTO carries no other
    /// identifier, so an edited headline arrives as one new note plus one
    /// missing note. Removing the missing one matters: ESPN renames bowl
    /// sponsors ("Citrus Bowl" became "Ethos Citrus Bowl" in 2026-12), and
    /// keeping both left two 'event' notes on six bowls. Every matchup query
    /// joins that note, so those contests came back twice and the league
    /// schedule sync failed the whole postseason week on a duplicate
    /// PickemGroupMatchup.
    /// </para>
    /// <para>
    /// An empty or missing notes array is NOT treated as "remove everything":
    /// it is left alone, as before, so a payload that momentarily omits notes
    /// cannot wipe them.
    /// </para>
    /// </summary>
    private async Task ProcessNotesOnUpdate(
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        if (externalDto.Notes is null || externalDto.Notes.Count == 0)
        {
            return;
        }

        // Read existing notes WITHOUT pulling them into the change tracker
        // via the parent's Notes navigation. Loading the nav on the tracked
        // competition would trigger EF's optimistic-concurrency check on
        // the collection — same concern documented at the top of
        // ProcessInternal for Competitors.
        var existingNotes = await _dataContext.Set<CompetitionNote>()
            .AsNoTracking()
            .Where(n => n.CompetitionId == competition.Id)
            .Select(n => new { n.Id, n.Type, n.Headline })
            .ToListAsync();

        var incomingSet = externalDto.Notes
            .Select(n => (n.Type, n.Headline))
            .ToHashSet();

        // Only the stale rows are attached, never the whole collection: the
        // instance this context already tracks if there is one, otherwise a
        // stub. A sibling update deleting the same stale row first fails
        // this save with a concurrency exception; the retry no longer sees
        // the row and succeeds.
        var notesSet = _dataContext.Set<CompetitionNote>();
        var removedCount = 0;
        foreach (var stale in existingNotes.Where(n => !incomingSet.Contains((n.Type, n.Headline))))
        {
            var tracked = notesSet.Local.FirstOrDefault(n => n.Id == stale.Id);
            notesSet.Remove(tracked ?? new CompetitionNote
            {
                Id = stale.Id,
                Type = stale.Type,
                Headline = stale.Headline,
                CompetitionId = competition.Id
            });
            removedCount++;
        }

        if (removedCount > 0)
        {
            _logger.LogInformation(
                "Removed {Count} CompetitionNote(s) ESPN no longer publishes. CompetitionId={CompetitionId}",
                removedCount, competition.Id);
        }

        var existingSet = existingNotes
            .Select(t => (t.Type, t.Headline))
            .ToHashSet();

        var addedCount = 0;
        foreach (var note in externalDto.Notes)
        {
            if (existingSet.Contains((note.Type, note.Headline)))
            {
                continue;
            }

            _dataContext.Set<CompetitionNote>().Add(new CompetitionNote
            {
                Type = note.Type,
                Headline = note.Headline,
                CompetitionId = competition.Id
            });
            existingSet.Add((note.Type, note.Headline));
            addedCount++;
        }

        if (addedCount > 0)
        {
            _logger.LogInformation(
                "Added {Count} new CompetitionNote(s) on update. CompetitionId={CompetitionId}",
                addedCount, competition.Id);
        }
    }

    /// <summary>
    /// Dedupe-aware variant of <see cref="ProcessLinks"/> for the update path.
    /// Same rationale as <see cref="ProcessNotesOnUpdate"/>: CurrentValues.SetValues
    /// only copies scalar properties, so the Links navigation never reached
    /// the DB on the update path. ESPN adds links post-game (boxscore,
    /// gamecast, recap) that would have been silently dropped.
    ///
    /// <para>
    /// Natural identity is <c>(CompetitionId, SourceUrlHash)</c> — the URL
    /// itself uniquely identifies a link's target. Text changes on the same
    /// URL (e.g. "Box Score" → "Box Score (Final)") aren't surfaced here;
    /// they'd require a richer diff. Accepted trade-off for the same reason
    /// as the notes case: a stale-text row beats a missing link.
    /// </para>
    /// </summary>
    private async Task ProcessLinksOnUpdate(
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        if (externalDto.Links is null || externalDto.Links.Count == 0)
        {
            return;
        }

        var existingHashes = await _dataContext.Set<CompetitionLink>()
            .AsNoTracking()
            .Where(l => l.CompetitionId == competition.Id)
            .Select(l => l.SourceUrlHash)
            .ToListAsync();

        var existingSet = existingHashes.ToHashSet();

        var addedCount = 0;
        foreach (var link in externalDto.Links)
        {
            var sourceUrlHash = HashProvider.GenerateHashFromUri(link.Href);

            if (existingSet.Contains(sourceUrlHash))
            {
                continue;
            }

            _dataContext.Set<CompetitionLink>().Add(new CompetitionLink
            {
                Id = Guid.NewGuid(),
                CompetitionId = competition.Id,
                Rel = string.Join("|", link.Rel),
                Href = link.Href.ToCleanUrl(),
                Text = link.Text,
                ShortText = link.ShortText,
                IsExternal = link.IsExternal,
                IsPremium = link.IsPremium,
                SourceUrlHash = sourceUrlHash
            });
            existingSet.Add(sourceUrlHash);
            addedCount++;
        }

        if (addedCount > 0)
        {
            _logger.LogInformation(
                "Added {Count} new CompetitionLink(s) on update. CompetitionId={CompetitionId}",
                addedCount, competition.Id);
        }
    }

    private static void ProcessLinks(
        ProcessDocumentCommand command,
        EspnEventCompetitionDtoBase externalDto,
        CompetitionBase competition)
    {
        if (externalDto.Links?.Any() != true)
            return;

        foreach (var link in externalDto.Links)
        {
            competition.Links.Add(new CompetitionLink()
            {
                Id = Guid.NewGuid(),
                CompetitionId = competition.Id,
                Rel = string.Join("|", link.Rel),
                Href = link.Href.ToCleanUrl(),
                Text = link.Text,
                ShortText = link.ShortText,
                IsExternal = link.IsExternal,
                IsPremium = link.IsPremium,
                SourceUrlHash = HashProvider.GenerateHashFromUri(link.Href)
            });
        }
    }
}
