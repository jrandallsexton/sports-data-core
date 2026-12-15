using MassTransit;

namespace SportsData.Notification.Application.Consumers
{
    /// <summary>
    /// Gives Notification's <see cref="PickemGroupWeekMatchupsGeneratedConsumer"/> its own queue.
    /// The kebab-case formatter would otherwise name it "pickem-group-week-matchups-generated", the
    /// same queue as the API's same-named consumer. Notification connects to
    /// the API broker (rabbitmq-api), so in production the two were competing
    /// consumers and each message reached only one service (found 2026-12-14:
    /// a league created that day was projected here but never set up by the
    /// API).
    /// </summary>
    public class PickemGroupWeekMatchupsGeneratedConsumerDefinition : ConsumerDefinition<PickemGroupWeekMatchupsGeneratedConsumer>
    {
        public const string QueueName = "notification-pickem-group-week-matchups-generated";

        public PickemGroupWeekMatchupsGeneratedConsumerDefinition()
        {
            EndpointName = QueueName;
        }
    }
}
