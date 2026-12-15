using SportsData.Core.Common;

namespace SportsData.Api.Application.UI.Season.Queries.GetCfpBracket;

public class GetCfpBracketQuery
{
    public required int SeasonYear { get; init; }

    public required Sport Sport { get; init; }
}
