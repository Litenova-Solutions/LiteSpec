// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screenCapabilities: Record<string, readonly string[]> = {
  "/": [],
  "/holds/new": ["permission/place-hold"],
  "/loans": ["permission/borrow-copy", "permission/manage-copies", "permission/place-hold", "permission/read-loans"],
  "/loans/{loan}": ["permission/read-loans"],
  "/shelf-check": ["permission/manage-copies"],
  "/sign-in": [],
};
