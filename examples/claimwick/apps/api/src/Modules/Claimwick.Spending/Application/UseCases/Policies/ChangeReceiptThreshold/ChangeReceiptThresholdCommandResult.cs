namespace Claimwick.Spending.Application.UseCases.Policies.ChangeReceiptThreshold;

internal sealed record ChangeReceiptThresholdCommandResult(decimal Threshold, string Currency);
