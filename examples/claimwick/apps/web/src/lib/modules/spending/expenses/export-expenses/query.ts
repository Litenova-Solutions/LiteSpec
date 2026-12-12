// The export call of the Claimwick reimbursements report: asks for the
// approved expenses and saves the rows to the reader's downloads as one CSV
// file, one row per approved expense.
import { exportExpenses } from "@claimwick/api";
import { approvedExpensesFileName } from "./types.ts";

const csvHeader = "expenseId,amount,currency,approver,approvedAt";

export async function exportExpensesDownload(): Promise<void> {
  const result = await exportExpenses({ throwOnError: true });
  const lines = result.rows.map((row) =>
    [row.expenseId, String(row.amount), row.currency, row.approver, row.approvedAt].join(","),
  );
  const file = new Blob([[csvHeader, ...lines].join("\n")], { type: "text/csv" });
  const url = URL.createObjectURL(file);
  const link = document.createElement("a");
  link.href = url;
  link.download = approvedExpensesFileName;
  link.click();
  URL.revokeObjectURL(url);
}
