using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.CashPlanning.GetPlannedCashFlows;

// The definitions themselves (not their dates); a company has tens of them, so no paging.
public sealed record GetPlannedCashFlowsQuery : IQuery<IReadOnlyList<PlannedCashFlowResponse>>;
