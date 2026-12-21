// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.shelf-check */
import type { RefusalUnionFor } from "./shared.generated";

export const libraryAppShelfCheckContract = {
  id: "screen/library-app.shelf-check",
  route: "/shelf-check",
  archetype: "custom",
  template: "PageFrame",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/shelf-check",
  offers: ["use-case/lending.register-copy", "use-case/lending.retire-copy"] as const,
  permissions: ["permission/manage-copies"] as const,
  states: [] as const,
  operations: {
    "use-case/lending.register-copy": {
      operationId: "RegisterCopy",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.copy-already-registered", "not-found"] as const,
    },
    "use-case/lending.retire-copy": {
      operationId: "RetireCopy",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.copy-on-loan", "not-found"] as const,
    },
  } as const,
  leadsTo: {} as const,
} as const;

export type ShelfCheckRefusals = RefusalUnionFor<typeof libraryAppShelfCheckContract>;
