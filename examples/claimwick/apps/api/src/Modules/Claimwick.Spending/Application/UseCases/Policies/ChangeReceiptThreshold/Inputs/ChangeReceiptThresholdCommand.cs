using LiteBus.Commands.Abstractions;
using Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;

namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Inputs;

internal sealed record ChangeReceiptThresholdCommand(decimal Threshold, string Currency) : ICommand<ChangeReceiptThresholdCommandResult>;
