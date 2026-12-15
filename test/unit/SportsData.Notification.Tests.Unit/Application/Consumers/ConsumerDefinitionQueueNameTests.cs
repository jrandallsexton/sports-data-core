using FluentAssertions;

using MassTransit;

using SportsData.Notification.Application.Consumers;

using Xunit;

namespace SportsData.Notification.Tests.Unit.Application.Consumers;

/// <summary>
/// Notification shares the API broker, and these five consumer classes have
/// the same names as API consumers. Without a definition the kebab-case
/// formatter gives both services the same queue, and each message reaches
/// only one of them. Each definition must therefore resolve to its own
/// "notification-" queue, never the default name the API's consumer uses.
/// </summary>
public class ConsumerDefinitionQueueNameTests
{
    public static TheoryData<IConsumerDefinition, string> Definitions => new()
    {
        { new ContestOddsUpdatedConsumerDefinition(), "contest-odds-updated" },
        { new ContestStartTimeUpdatedConsumerDefinition(), "contest-start-time-updated" },
        { new PickemGroupCreatedConsumerDefinition(), "pickem-group-created" },
        { new PickemGroupWeekMatchupsGeneratedConsumerDefinition(), "pickem-group-week-matchups-generated" },
        { new SeasonPollWeekCreatedConsumerDefinition(), "season-poll-week-created" },
    };

    [Theory]
    [MemberData(nameof(Definitions))]
    public void Definition_UsesItsOwnQueue_NotTheApiConsumersQueue(IConsumerDefinition definition, string sharedQueueName)
    {
        var endpointName = definition.GetEndpointName(KebabCaseEndpointNameFormatter.Instance);

        endpointName.Should().Be($"notification-{sharedQueueName}");
    }
}
