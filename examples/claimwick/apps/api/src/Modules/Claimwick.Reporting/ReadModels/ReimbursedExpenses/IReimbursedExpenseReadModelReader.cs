namespace Claimwick.Reporting.ReadModels.ReimbursedExpenses;

/// <summary>Reads the reimbursed expenses that the read model keeps.</summary>
/// <implements>read-model/reporting.reimbursed-expense</implements>
internal interface IReimbursedExpenseReadModelReader
{
    /// <summary>Lists the reimbursed expenses, newest first.</summary>
    Task<IReadOnlyList<ReimbursedExpenseReadModel>> ListAsync(CancellationToken cancellationToken);
}
