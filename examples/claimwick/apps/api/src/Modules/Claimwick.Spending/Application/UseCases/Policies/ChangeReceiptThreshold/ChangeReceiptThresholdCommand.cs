using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold;

internal sealed record ChangeReceiptThresholdCommand(decimal Threshold, string Currency) : ICommand<ChangeReceiptThresholdCommandResult>;
