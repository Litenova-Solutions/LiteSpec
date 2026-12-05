using Claimwick.Spending.Contracts.Expenses;
using Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Outputs;
using Claimwick.Spending.Domain.Receipts.Values;
using LiteBus.Commands.Abstractions;

namespace Claimwick.Spending.Application.UseCases.Module.AttachReceipt.Inputs;

internal sealed record AttachReceiptCommand(ReceiptId ReceiptId, ExpenseId ExpenseId, DateTimeOffset AttachedAt) : ICommand<AttachReceiptCommandResult>;
