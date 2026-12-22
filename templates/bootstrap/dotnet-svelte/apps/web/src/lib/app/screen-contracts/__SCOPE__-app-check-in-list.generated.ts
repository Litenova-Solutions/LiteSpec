// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/__SCOPE__-app.check-in-list */
import type { FilterFor, RefusalUnionFor, RowFor } from "./shared.generated";

export const teamExpensesAppCheckInListContract = {
  id: "screen/__SCOPE__-app.check-in-list",
  route: "/check-ins",
  archetype: "list",
  template: "ListPage",
  shell: "ListScreenShell",
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/check-ins",
  offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
  permissions: [] as const,
  states: ["loading", "first-use", "error", "forbidden"] as const,
  operations: {
    "use-case/health.list-check-ins": {
      operationId: "ListCheckIns",
      kind: "query",
      refusals: ["authorization.forbidden", "unauthenticated"] as const,
      queryKey: ["health", "list-check-ins"] as const,
    },
    "use-case/health.read-check-in": {
      operationId: "ReadCheckIn",
      kind: "query",
      refusals: ["authorization.forbidden", "health.check-in-unknown", "not-found", "unauthenticated"] as const,
      queryKey: ["health", "read-check-in"] as const,
    },
    "use-case/health.record-check-in": {
      operationId: "RecordCheckIn",
      kind: "command",
      refusals: ["authorization.forbidden", "not-found", "unauthenticated"] as const,
    },
  } as const,
  columns: [
    { name: "checkInId", kind: "id" },
    { name: "recordedAt", kind: "date-time" },
    { name: "note", kind: "text" },
    { name: "state", kind: "text" },
  ] as const,
  list: {
    filters: [] as const,
    inputs: [] as const,
    identity: "checkInId",
    rowOpens: "screen/__SCOPE__-app.check-in-record",
    defaultLimit: null,
  } as const,
  leadsTo: {
    "screen/__SCOPE__-app.check-in-record": (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
    "screen/__SCOPE__-app.home": (): string => "/",
  } as const,
} as const;

export type CheckInListRow = RowFor<typeof teamExpensesAppCheckInListContract>;
export type CheckInListFilter = FilterFor<typeof teamExpensesAppCheckInListContract>;
export type CheckInListRefusals = RefusalUnionFor<typeof teamExpensesAppCheckInListContract>;
