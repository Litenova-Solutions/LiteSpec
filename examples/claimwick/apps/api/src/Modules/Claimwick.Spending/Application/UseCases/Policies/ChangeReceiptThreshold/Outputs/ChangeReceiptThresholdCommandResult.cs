namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold.Outputs;

internal sealed record ChangeReceiptThresholdCommandResult(decimal Threshold, string Currency);
