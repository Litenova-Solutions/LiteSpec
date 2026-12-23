// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/__SCOPE__-app.home */
import type { RefusalUnionFor } from "./shared.generated";

export const teamExpensesAppHomeContract = {
  id: "screen/__SCOPE__-app.home",
  route: "/",
  archetype: "home",
  template: "HomePage",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/",
  offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
  permissions: [] as const,
  states: [] as const,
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
  leadsTo: {
    "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
  } as const,
} as const;

export type HomeRefusals = RefusalUnionFor<typeof teamExpensesAppHomeContract>;
