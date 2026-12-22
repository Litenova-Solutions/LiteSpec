// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const permissions = {
  LendingBorrowCopy: "permission/borrow-copy",
  LendingManageCopies: "permission/manage-copies",
  LendingPlaceHold: "permission/place-hold",
  LendingReadLoans: "permission/read-loans",
} as const;
export type PermissionId = (typeof permissions)[keyof typeof permissions];
