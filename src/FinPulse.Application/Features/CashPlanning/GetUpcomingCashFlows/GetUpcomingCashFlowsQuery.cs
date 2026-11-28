using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.CashPlanning.GetUpcomingCashFlows;

// "What do I have to pay or collect in this window?" Both dates optional: today and today + 90 days.
public sealed record GetUpcomingCashFlowsQuery(DateOnly? From, DateOnly? To) : IQuery<IReadOnlyList<UpcomingCashFlowResponse>>
{
    public const int DefaultDays = 90;
    public const int MaxDays = 366;
}
