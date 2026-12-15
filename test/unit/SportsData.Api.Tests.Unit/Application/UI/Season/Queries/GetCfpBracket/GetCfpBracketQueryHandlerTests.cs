using FluentAssertions;

using Moq;

using SportsData.Api.Application.UI.Season.Queries.GetCfpBracket;
using SportsData.Core.Common;
using SportsData.Core.Dtos.Canonical;
using SportsData.Core.Infrastructure.Clients.Season;

using Xunit;

namespace SportsData.Api.Tests.Unit.Application.UI.Season.Queries.GetCfpBracket;

public class GetCfpBracketQueryHandlerTests : ApiTestBase<GetCfpBracketQueryHandler>
{
    private readonly Mock<IProvideSeasons> _seasonClientMock;

    public GetCfpBracketQueryHandlerTests()
    {
        _seasonClientMock = new Mock<IProvideSeasons>();
        Mocker.GetMock<ISeasonClientFactory>()
            .Setup(x => x.Resolve(It.IsAny<Sport>()))
            .Returns(_seasonClientMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_NcaaFootball_PassesTheProducerBracketThrough()
    {
        var expected = new CfpBracketDto
        {
            SeasonYear = 2026,
            FirstRound = [new CfpBracketGameDto { ContestId = Guid.NewGuid() }]
        };
        _seasonClientMock
            .Setup(x => x.GetCfpBracket(2026, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Success<CfpBracketDto>(expected));

        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery { SeasonYear = 2026, Sport = Sport.FootballNcaa });

        Mocker.GetMock<ISeasonClientFactory>().Verify(x => x.Resolve(Sport.FootballNcaa), Times.Once);
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task ExecuteAsync_OtherSport_ReturnsAnEmptyBracketWithoutCallingTheProducer()
    {
        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery { SeasonYear = 2026, Sport = Sport.FootballNfl });

        result.IsSuccess.Should().BeTrue();
        result.Value.SeasonYear.Should().Be(2026);
        result.Value.FirstRound.Should().BeEmpty();
        result.Value.Championship.Should().BeNull();
        Mocker.GetMock<ISeasonClientFactory>().Verify(x => x.Resolve(It.IsAny<Sport>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesProducerFailure()
    {
        _seasonClientMock
            .Setup(x => x.GetCfpBracket(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Failure<CfpBracketDto>(default!, ResultStatus.Error, []));

        var result = await Mocker.CreateInstance<GetCfpBracketQueryHandler>()
            .ExecuteAsync(new GetCfpBracketQuery { SeasonYear = 2026, Sport = Sport.FootballNcaa });

        result.IsSuccess.Should().BeFalse();
        result.Status.Should().Be(ResultStatus.Error);
    }
}
