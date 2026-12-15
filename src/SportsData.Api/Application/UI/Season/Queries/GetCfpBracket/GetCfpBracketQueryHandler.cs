using SportsData.Core.Common;
using SportsData.Core.Dtos.Canonical;
using SportsData.Core.Infrastructure.Clients.Season;

namespace SportsData.Api.Application.UI.Season.Queries.GetCfpBracket;

public interface IGetCfpBracketQueryHandler
{
    Task<Result<CfpBracketDto>> ExecuteAsync(
        GetCfpBracketQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The College Football Playoff bracket for a season, from the sport's
/// Producer. Only NCAA football has one; any other sport gets an empty
/// bracket without a Producer call.
/// </summary>
public class GetCfpBracketQueryHandler : IGetCfpBracketQueryHandler
{
    private readonly ILogger<GetCfpBracketQueryHandler> _logger;
    private readonly ISeasonClientFactory _seasonClientFactory;

    public GetCfpBracketQueryHandler(
        ILogger<GetCfpBracketQueryHandler> logger,
        ISeasonClientFactory seasonClientFactory)
    {
        _logger = logger;
        _seasonClientFactory = seasonClientFactory;
    }

    public async Task<Result<CfpBracketDto>> ExecuteAsync(
        GetCfpBracketQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.Sport != Sport.FootballNcaa)
            return new Success<CfpBracketDto>(new CfpBracketDto { SeasonYear = query.SeasonYear });

        var result = await _seasonClientFactory.Resolve(query.Sport)
            .GetCfpBracket(query.SeasonYear, cancellationToken);

        if (!result.IsSuccess)
        {
            _logger.LogWarning(
                "Failed to get CFP bracket. SeasonYear={SeasonYear}, Status={Status}",
                query.SeasonYear,
                result.Status);
        }

        return result;
    }
}
