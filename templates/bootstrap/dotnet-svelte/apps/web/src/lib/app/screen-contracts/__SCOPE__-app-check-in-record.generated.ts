// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/__SCOPE__-app.check-in-record */
import type { RefusalUnionFor, TemplateValue } from "./shared.generated";

export const teamExpensesAppCheckInRecordContract = {
  id: "screen/__SCOPE__-app.check-in-record",
  route: "/check-ins/{checkInId}",
  archetype: "detail",
  template: "DetailPage",
  shell: "DetailScreenShell",
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
  offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
  permissions: [] as const,
  states: ["loading", "not-found", "error", "forbidden"] as const,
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
  detail: {
    read: "use-case/health.read-check-in",
    identity: "checkInId",
    facts: [
      { name: "checkInId", kind: "id" },
      { name: "recordedAt", kind: "date-time" },
      { name: "note", kind: "text" },
      { name: "state", kind: "text" },
    ] as const,
  } as const,
  leadsTo: {
    "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
  } as const,
} as const;

export type CheckInRecordDetail = Record<typeof teamExpensesAppCheckInRecordContract["detail"]["facts"][number]["name"], TemplateValue>;
export type CheckInRecordRefusals = RefusalUnionFor<typeof teamExpensesAppCheckInRecordContract>;
