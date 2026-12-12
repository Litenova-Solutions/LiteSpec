// Written by litespec sync from the records. Edit the records, then run litespec sync.
import type { PermissionId } from "./permissions";
export const screenCapabilities: Record<string, readonly PermissionId[]> = {
  "/": ["permission/list-expenses"],
  "/expenses": ["permission/list-expenses", "permission/request-expense"],
  "/expenses/new": ["permission/list-expenses", "permission/request-expense"],
  "/expenses/{expenseId}": ["permission/approve-expense", "permission/list-expenses", "permission/post-reimbursement", "permission/read-expense", "permission/request-expense"],
  "/expenses/{expenseId}/decision": ["permission/approve-expense", "permission/list-expenses", "permission/read-expense"],
  "/expenses/{expenseId}/erasure": ["permission/remove-personal-data"],
  "/expenses/{expenseId}/submitted": ["permission/list-expenses"],
  "/reports": ["permission/export-expenses", "permission/list-reimbursed-expenses"],
  "/settings": ["permission/manage-policy", "permission/manage-reminder-preference"],
};
