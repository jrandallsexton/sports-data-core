using AutoFixture;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;

using SportsData.Core.Common;
using SportsData.Core.Common.Hashing;
using SportsData.Core.Extensions;
using SportsData.Core.Infrastructure.DataSources.Espn.Dtos.Common;
using SportsData.Producer.Application.Documents.Processors.Commands;
using SportsData.Producer.Application.Documents.Processors.Providers.Espn.Common;
using SportsData.Producer.Application.Documents.Processors.Providers.Espn.Football;
using SportsData.Producer.Infrastructure.Data.Entities;
using SportsData.Producer.Infrastructure.Data.Football;
using SportsData.Producer.Infrastructure.Data.Football.Entities;

using Xunit;

namespace SportsData.Producer.Tests.Unit.Application.Documents.Processors.Providers.Espn.Common
{
    public class EventCompetitionCompetitorDocumentProcessorTests
        : ProducerTestBase<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>
    {
        private static readonly DateTime FixedTestNow = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public async Task WhenJsonIsValid_DtoDeserializes()
        {
            // arrange
            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");

            // act
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            // assert
            dto.Should().NotBeNull();

            // factual assertions based on the test JSON

        }

        [Fact]
        public async Task WhenEntityAlreadyExists_AndDesignationsChanged_ShouldSyncHomeAwayOrderWinner()
        {
            // A neutral-site home/away re-designation must flow onto the
            // existing competitor row — previously the update path logged
            // dto.HomeAway but never wrote it, freezing rows at first
            // ingestion. Fixture: homeAway=home, order=0, winner=false.

            // arrange
            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // Existing competitor row with STALE designations (opposite of the doc).
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = competitorIdentity.CanonicalId,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = "away",
                Order = 5,
                Winner = true,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new CompetitionCompetitorExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = competitorIdentity.CleanUrl,
                        SourceUrlHash = competitorIdentity.UrlHash,
                        Value = competitorIdentity.UrlHash
                    }
                ]
            });
            await FootballDataContext.SaveChangesAsync();

            var command = Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, competitorIdentity.UrlHash)
                .OmitAutoProperties()
                .Create();

            // act
            await sut.ProcessAsync(command);

            // assert — designations now track the document
            var saved = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .Where(x => x.Id == competitorIdentity.CanonicalId)
                .Select(x => new { x.HomeAway, x.Order, x.Winner })
                .FirstAsync();
            saved.HomeAway.Should().Be("home");
            saved.Order.Should().Be(0);
            saved.Winner.Should().BeFalse();
        }

        [Theory]
        [InlineData(99)]   // frozen at first ingestion (pre-poll schedule load)
        [InlineData(null)] // created from a document without curatedRank
        public async Task WhenEntityAlreadyExists_AndCuratedRankChanged_ShouldSyncCuratedRank(int? storedRank)
        {
            // CuratedRankCurrent was written only at creation, so the 2026
            // NCAA schedule (loaded before the preseason poll) stayed at 99
            // for every competitor. The update path must track the
            // document. Fixture: curatedRank.current = 13.

            // arrange
            var (sut, json, competitorIdentity, competitionId) =
                await SeedExistingCompetitorAsync(storedRank);

            var command = BuildCommand(json, competitionId, competitorIdentity.UrlHash);

            // act
            await sut.ProcessAsync(command);

            // assert
            var saved = await FootballDataContext.CompetitionCompetitors
                .OfType<FootballCompetitionCompetitor>()
                .AsNoTracking()
                .Where(x => x.Id == competitorIdentity.CanonicalId)
                .Select(x => x.CuratedRankCurrent)
                .FirstAsync();
            saved.Should().Be(13);
        }

        [Fact]
        public async Task WhenEntityAlreadyExists_AndDocumentHasNoCuratedRank_ShouldKeepStoredRank()
        {
            // A document missing curatedRank must not erase a captured rank.

            // arrange
            var (sut, json, competitorIdentity, competitionId) =
                await SeedExistingCompetitorAsync(storedRank: 7);

            var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            node.Remove("curatedRank");

            var command = BuildCommand(node.ToJsonString(), competitionId, competitorIdentity.UrlHash);

            // act
            await sut.ProcessAsync(command);

            // assert
            var saved = await FootballDataContext.CompetitionCompetitors
                .OfType<FootballCompetitionCompetitor>()
                .AsNoTracking()
                .Where(x => x.Id == competitorIdentity.CanonicalId)
                .Select(x => x.CuratedRankCurrent)
                .FirstAsync();
            saved.Should().Be(7);
        }

        private async Task<(FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext> Sut,
            string Json, ExternalRefIdentity CompetitorIdentity, Guid CompetitionId)>
            SeedExistingCompetitorAsync(int? storedRank)
        {
            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // Designations match the fixture so only the rank differs.
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = competitorIdentity.CanonicalId,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = "home",
                Order = 0,
                Winner = false,
                CuratedRankCurrent = storedRank,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new CompetitionCompetitorExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = competitorIdentity.CleanUrl,
                        SourceUrlHash = competitorIdentity.UrlHash,
                        Value = competitorIdentity.UrlHash
                    }
                ]
            });
            await FootballDataContext.SaveChangesAsync();

            return (sut, json, competitorIdentity, competitionId);
        }

        private ProcessDocumentCommand BuildCommand(string json, Guid competitionId, string urlHash) =>
            Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, urlHash)
                .OmitAutoProperties()
                .Create();

        [Fact]
        public void SwapParkingValue_FitsHomeAwayColumn()
        {
            // HomeAway is varchar(10) and the InMemory provider does NOT
            // enforce column lengths — the first deploy shipped a 12-char
            // parking value and every full-swap document failed with
            // Postgres 22001. This pins the length where the provider can't,
            // for the legacy sentinel AND both side-derived parking values.
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .SwapParkingValue.Length.Should().BeLessThanOrEqualTo(10);
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingSideFor("home").Length.Should().BeLessThanOrEqualTo(10);
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingSideFor("away").Length.Should().BeLessThanOrEqualTo(10);
        }

        [Fact]
        public void ParkingSideAndOrder_AreDistinctPerRow()
        {
            // Both competitor documents of one competition can park
            // CONCURRENTLY (30 Hangfire workers, at-least-once delivery). A
            // single shared sentinel would make the second park collide on
            // the unique index — parking values must therefore differ
            // whenever the rows' real designations differ, and parked orders
            // must be negative so they never collide with real orders.
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingSideFor("home").Should().NotBe(
                    EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>.ParkingSideFor("away"));

            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingOrderFor(0).Should().BeNegative();
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingOrderFor(1).Should().BeNegative();
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingOrderFor(2).Should().BeNegative();
            EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>
                .ParkingOrderFor(0).Should().NotBe(
                    EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>.ParkingOrderFor(1));
        }

        [Fact]
        public async Task WhenNewCompetitorClaimsOccupiedSide_ShouldRelocateStaleOccupant()
        {
            // The 2026-08-29 Howard @ Alabama A&M jam: ESPN re-designated
            // home/away, our DB held the OLD home occupant, and the new
            // competitor's insert collided with the (CompetitionId, HomeAway)
            // unique index forever. The occupant must be relocated to the
            // vacant opposite side before the insert.

            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // The STALE occupant: a different franchise's row holding the
            // side the document claims (fixture: home). No row exists for
            // the document's own competitor.
            var occupantId = Guid.NewGuid();
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = occupantId,
                CompetitionId = competitionId,
                FranchiseSeasonId = Guid.NewGuid(),
                HomeAway = "home",
                Order = 0,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            var command = Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, competitorIdentity.UrlHash)
                .OmitAutoProperties()
                .Create();

            await sut.ProcessAsync(command);

            var occupant = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == occupantId);
            occupant.HomeAway.Should().Be("away", "the stale occupant belongs on the vacated side");

            var created = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == competitorIdentity.CanonicalId);
            created.HomeAway.Should().Be("home");
        }

        [Fact]
        public async Task WhenBothCompetitorsSwapSides_ShouldSwapWithoutCollision()
        {
            // Full re-designation: OUR row holds away, the other franchise's
            // row holds home, and the document says we are now home. Both
            // rows must end swapped — the parking step keeps the relocation
            // from colliding with our own row.

            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // OUR row, keyed by the document's UrlHash, currently away.
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = competitorIdentity.CanonicalId,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = "away",
                Order = 0,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new CompetitionCompetitorExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = competitorIdentity.CleanUrl,
                        SourceUrlHash = competitorIdentity.UrlHash,
                        Value = competitorIdentity.UrlHash
                    }
                ]
            });

            // The other franchise's row, currently home.
            var occupantId = Guid.NewGuid();
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = occupantId,
                CompetitionId = competitionId,
                FranchiseSeasonId = Guid.NewGuid(),
                HomeAway = "home",
                Order = 1,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            var command = Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, competitorIdentity.UrlHash)
                .OmitAutoProperties()
                .Create();

            await sut.ProcessAsync(command);

            var ours = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == competitorIdentity.CanonicalId);
            ours.HomeAway.Should().Be("home");

            var occupant = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == occupantId);
            occupant.HomeAway.Should().Be("away");
        }

        [Fact]
        public async Task WhenBothCompetitorsSwapOrders_ShouldRelocateOccupantOrder()
        {
            // ESPN re-designation flips Order together with HomeAway, but the
            // (CompetitionId, Order) unique index was never part of the swap
            // choreography — 2026-09-07 Wisconsin/Notre Dame at Lambeau: the
            // tail save collided on Order, stranding the parked row. Fixture
            // doc: home/0. OUR row holds home/1; the occupant holds away/0.
            // Both orders must end swapped.

            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // OUR row: correct side already, stale order (1 where doc says 0).
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = competitorIdentity.CanonicalId,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = "home",
                Order = 1,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new CompetitionCompetitorExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = competitorIdentity.CleanUrl,
                        SourceUrlHash = competitorIdentity.UrlHash,
                        Value = competitorIdentity.UrlHash
                    }
                ]
            });

            // The other franchise's row holds the order our document claims.
            var occupantId = Guid.NewGuid();
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = occupantId,
                CompetitionId = competitionId,
                FranchiseSeasonId = Guid.NewGuid(),
                HomeAway = "away",
                Order = 0,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            var command = Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, competitorIdentity.UrlHash)
                .OmitAutoProperties()
                .Create();

            await sut.ProcessAsync(command);

            var ours = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == competitorIdentity.CanonicalId);
            ours.Order.Should().Be(0);
            ours.HomeAway.Should().Be("home");

            var occupant = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == occupantId);
            occupant.Order.Should().Be(1, "the stale occupant takes the order we vacated");
            occupant.HomeAway.Should().Be("away", "the order dance must not touch the occupant's side");
        }

        [Fact]
        public async Task WhenOccupantStrandedAtSwapParking_ShouldStillResolveOrderAndConverge()
        {
            // The exact 2026-09-07 WI/ND production shape, from the failing
            // document's perspective: a prior crashed swap left the OTHER
            // franchise's row at HomeAway='swap' still holding Order 0; OUR
            // row is home/1; the doc says home/0. The side dance finds no
            // occupant (nobody holds 'home'), so only the Order dance can
            // free slot 0. End state: ours home/0; the stranded row keeps
            // 'swap' but moves to Order 1 (its own document heals its side).

            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });

            // OUR row (Notre Dame in the incident): right side, stale order.
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = competitorIdentity.CanonicalId,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = "home",
                Order = 1,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new CompetitionCompetitorExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = competitorIdentity.CleanUrl,
                        SourceUrlHash = competitorIdentity.UrlHash,
                        Value = competitorIdentity.UrlHash
                    }
                ]
            });

            // The stranded row (Wisconsin in the incident): parked side,
            // still holding the order our document claims.
            var strandedId = Guid.NewGuid();
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = strandedId,
                CompetitionId = competitionId,
                FranchiseSeasonId = Guid.NewGuid(),
                HomeAway = EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>.SwapParkingValue,
                Order = 0,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            var command = Fixture.Build<ProcessDocumentCommand>()
                .With(x => x.Document, json)
                .With(x => x.DocumentType, DocumentType.EventCompetitionCompetitor)
                .With(x => x.SeasonYear, 2024)
                .With(x => x.SourceDataProvider, SourceDataProvider.Espn)
                .With(x => x.Sport, Sport.FootballNcaa)
                .With(x => x.ParentId, competitionId.ToString())
                .With(x => x.UrlHash, competitorIdentity.UrlHash)
                .OmitAutoProperties()
                .Create();

            await sut.ProcessAsync(command);

            var ours = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == competitorIdentity.CanonicalId);
            ours.HomeAway.Should().Be("home");
            ours.Order.Should().Be(0);

            var stranded = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstAsync(x => x.Id == strandedId);
            stranded.Order.Should().Be(1, "the stranded occupant vacates the order our document claims");
            stranded.HomeAway.Should().Be(
                EventCompetitionCompetitorDocumentProcessorBase<FootballDataContext>.SwapParkingValue,
                "only the stranded row's OWN document heals its side — the order dance must not touch it");
        }

        [Fact]
        public async Task WhenPlaceholderHoldsOurSide_AndOtherSideIsHeld_ShouldRemovePlaceholder()
        {
            // 2026-11/12 conference championships: the game was created with
            // two ESPN "TBD" competitors, then ESPN swapped the real teams
            // in. Relocating the home placeholder collided with the away
            // placeholder on (CompetitionId, HomeAway) on every retry (31k
            // Hangfire failures) and the placeholders survived into
            // finalization. The occupant is not one of the contest's teams,
            // so it was replaced, not re-designated: remove it.
            var (sut, json, competitorIdentity, ownFranchiseSeasonId) = await CreateSutWithFixtureTeamAsync();

            var realAwayFranchiseSeasonId = Guid.NewGuid();
            var (competitionId, _) = await SeedCompetitionWithContestAsync(
                homeFranchiseSeasonId: ownFranchiseSeasonId,
                awayFranchiseSeasonId: realAwayFranchiseSeasonId);

            var homePlaceholderId = await SeedCompetitorRowAsync(competitionId, Guid.NewGuid(), "home", 0);
            var awayPlaceholderId = await SeedCompetitorRowAsync(competitionId, Guid.NewGuid(), "away", 1);

            await sut.ProcessAsync(BuildCommand(json, competitionId, competitorIdentity.UrlHash));

            var rows = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .Where(x => x.CompetitionId == competitionId)
                .ToListAsync();

            rows.Should().NotContain(x => x.Id == homePlaceholderId, "the replaced placeholder is removed");

            var ours = rows.Single(x => x.Id == competitorIdentity.CanonicalId);
            ours.HomeAway.Should().Be("home");
            ours.Order.Should().Be(0);
            ours.FranchiseSeasonId.Should().Be(ownFranchiseSeasonId);

            var awayPlaceholder = rows.Single(x => x.Id == awayPlaceholderId);
            awayPlaceholder.HomeAway.Should().Be("away", "processing our side's document must not touch the other side's row; only that side's own document replaces it");
            awayPlaceholder.Order.Should().Be(1);
        }

        [Fact]
        public async Task WhenPlaceholderHoldsOurSide_AndOtherSideIsEmpty_ShouldRemovePlaceholderNotRelocateIt()
        {
            // Sibling race (2026-12-06 local E2E, North Dakota at Mercer): the
            // home and away documents run in parallel. The sibling has just
            // removed its own placeholder but not yet inserted its team, so
            // the other side is momentarily empty. Relocating our side's
            // placeholder into it collided with the sibling's insert; a
            // non-contest occupant must be removed whether or not the other
            // side is held.
            var (sut, json, competitorIdentity, ownFranchiseSeasonId) = await CreateSutWithFixtureTeamAsync();

            var (competitionId, _) = await SeedCompetitionWithContestAsync(
                homeFranchiseSeasonId: ownFranchiseSeasonId,
                awayFranchiseSeasonId: Guid.NewGuid());

            var homePlaceholderId = await SeedCompetitorRowAsync(competitionId, Guid.NewGuid(), "home", 0);

            await sut.ProcessAsync(BuildCommand(json, competitionId, competitorIdentity.UrlHash));

            var rows = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .Where(x => x.CompetitionId == competitionId)
                .ToListAsync();

            rows.Should().NotContain(x => x.Id == homePlaceholderId, "the placeholder is removed, not moved to the empty side");
            rows.Should().NotContain(x => x.HomeAway == "away", "the away side belongs to the sibling document's team");

            var ours = rows.Single();
            ours.Id.Should().Be(competitorIdentity.CanonicalId);
            ours.HomeAway.Should().Be("home");
            ours.FranchiseSeasonId.Should().Be(ownFranchiseSeasonId);
        }

        [Fact]
        public async Task WhenOccupantIsStillAContestTeam_ShouldNotRemoveIt()
        {
            // A stale queued document (e.g. an old placeholder competitor
            // retried after the real teams landed) must not delete a real
            // competitor: the occupant IS one of the contest's teams, so it
            // is left in place even though the other side is held.
            var (sut, json, competitorIdentity, _) = await CreateSutWithFixtureTeamAsync();

            var realHomeFranchiseSeasonId = Guid.NewGuid();
            var realAwayFranchiseSeasonId = Guid.NewGuid();
            var (competitionId, _) = await SeedCompetitionWithContestAsync(
                homeFranchiseSeasonId: realHomeFranchiseSeasonId,
                awayFranchiseSeasonId: realAwayFranchiseSeasonId);

            var realHomeId = await SeedCompetitorRowAsync(competitionId, realHomeFranchiseSeasonId, "home", 0);
            await SeedCompetitorRowAsync(competitionId, realAwayFranchiseSeasonId, "away", 1);

            // InMemory cannot enforce the unique index, so the old relocation
            // path runs to completion here; Postgres rejects it and the stale
            // document fails without changing data. What matters is that the
            // real competitor is never deleted.
            await sut.ProcessAsync(BuildCommand(json, competitionId, competitorIdentity.UrlHash));

            var realHome = await FootballDataContext.CompetitionCompetitors
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == realHomeId);
            realHome.Should().NotBeNull();
            realHome!.FranchiseSeasonId.Should().Be(realHomeFranchiseSeasonId);
        }

        [Fact]
        public async Task WhenNoContestRow_ShouldNotRemoveOccupant()
        {
            // Without the contest's teams there is no evidence the occupant
            // was replaced, so nothing is removed.
            var (sut, json, competitorIdentity, _) = await CreateSutWithFixtureTeamAsync();

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = Guid.NewGuid(),
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            var homeOccupantId = await SeedCompetitorRowAsync(competitionId, Guid.NewGuid(), "home", 0);
            await SeedCompetitorRowAsync(competitionId, Guid.NewGuid(), "away", 1);

            await sut.ProcessAsync(BuildCommand(json, competitionId, competitorIdentity.UrlHash));

            (await FootballDataContext.CompetitionCompetitors.AsNoTracking().AnyAsync(x => x.Id == homeOccupantId))
                .Should().BeTrue();
        }

        private async Task<(FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext> Sut,
            string Json, ExternalRefIdentity CompetitorIdentity, Guid FranchiseSeasonId)>
            CreateSutWithFixtureTeamAsync()
        {
            var generator = new ExternalRefIdentityGenerator();
            Mocker.Use<IGenerateExternalRefIdentities>(generator);
            var sut = Mocker.CreateInstance<FootballEventCompetitionCompetitorDocumentProcessor<FootballDataContext>>();

            var json = await LoadJsonTestData("EspnFootballNcaa/EspnFootballNcaaEventCompetitionCompetitor.json");
            var dto = json.FromJson<EspnEventCompetitionCompetitorDto>();

            var competitorIdentity = generator.Generate(dto!.Ref);
            var teamIdentity = generator.Generate(dto.Team.Ref);

            var franchiseSeasonId = Guid.NewGuid();
            await FootballDataContext.FranchiseSeasons.AddAsync(new FranchiseSeason
            {
                Id = franchiseSeasonId,
                Abbreviation = "TST",
                DisplayName = "Test FS",
                DisplayNameShort = "TFS",
                Slug = teamIdentity.CanonicalId.ToString(),
                Location = "Test Location",
                Name = "Test Franchise Season",
                ColorCodeHex = "#FFFFFF",
                ColorCodeAltHex = "#000000",
                IsActive = true,
                SeasonYear = 2024,
                FranchiseId = Guid.NewGuid(),
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid(),
                ExternalIds =
                [
                    new FranchiseSeasonExternalId
                    {
                        Id = Guid.NewGuid(),
                        Provider = SourceDataProvider.Espn,
                        SourceUrl = teamIdentity.CleanUrl,
                        SourceUrlHash = teamIdentity.UrlHash,
                        Value = teamIdentity.UrlHash
                    }
                ]
            });
            await FootballDataContext.SaveChangesAsync();

            return (sut, json, competitorIdentity, franchiseSeasonId);
        }

        private async Task<(Guid CompetitionId, Guid ContestId)> SeedCompetitionWithContestAsync(
            Guid homeFranchiseSeasonId,
            Guid awayFranchiseSeasonId)
        {
            var contestId = Guid.NewGuid();
            await FootballDataContext.Contests.AddAsync(new FootballContest
            {
                Id = contestId,
                Name = "Away at Home",
                ShortName = "AWY @ HOM",
                StartDateUtc = FixedTestNow,
                Sport = Sport.FootballNcaa,
                SeasonYear = 2024,
                HomeTeamFranchiseSeasonId = homeFranchiseSeasonId,
                AwayTeamFranchiseSeasonId = awayFranchiseSeasonId
            });

            var competitionId = Guid.NewGuid();
            await FootballDataContext.Competitions.AddAsync(new FootballCompetition
            {
                Id = competitionId,
                ContestId = contestId,
                Date = FixedTestNow,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();

            return (competitionId, contestId);
        }

        private async Task<Guid> SeedCompetitorRowAsync(
            Guid competitionId, Guid franchiseSeasonId, string homeAway, int order)
        {
            var id = Guid.NewGuid();
            await FootballDataContext.CompetitionCompetitors.AddAsync(new FootballCompetitionCompetitor
            {
                Id = id,
                CompetitionId = competitionId,
                FranchiseSeasonId = franchiseSeasonId,
                HomeAway = homeAway,
                Order = order,
                Winner = false,
                CreatedUtc = FixedTestNow,
                CreatedBy = Guid.NewGuid()
            });
            await FootballDataContext.SaveChangesAsync();
            return id;
        }
    }
}
