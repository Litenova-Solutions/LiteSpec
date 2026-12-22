// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.loans */
import type { RefusalUnionFor } from "./shared.generated";

export const libraryAppLoansContract = {
  id: "screen/library-app.loans",
  route: "/loans",
  archetype: "home",
  template: "HomePage",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/loans",
  offers: ["use-case/lending.borrow-copy", "use-case/lending.cancel-hold", "use-case/lending.extend-loan", "use-case/lending.list-loans", "use-case/lending.place-hold", "use-case/lending.register-copy", "use-case/lending.retire-copy", "use-case/lending.return-copy"] as const,
  permissions: ["permission/borrow-copy", "permission/manage-copies", "permission/place-hold", "permission/read-loans"] as const,
  states: ["empty", "loading", "error"] as const,
  operations: {
    "use-case/lending.borrow-copy": {
      operationId: "BorrowCopy",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.copy-not-available", "not-found"] as const,
    },
    "use-case/lending.cancel-hold": {
      operationId: "CancelHold",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.hold-not-waiting", "not-found"] as const,
    },
    "use-case/lending.extend-loan": {
      operationId: "ExtendLoan",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.extension-refused", "not-found"] as const,
    },
    "use-case/lending.list-loans": {
      operationId: "ListLoans",
      kind: "query",
      refusals: ["authorization.forbidden"] as const,
      queryKey: ["lending", "list-loans"] as const,
    },
    "use-case/lending.place-hold": {
      operationId: "PlaceHold",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.hold-already-waiting", "not-found"] as const,
    },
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
    "use-case/lending.return-copy": {
      operationId: "ReturnCopy",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.loan-not-active", "not-found"] as const,
    },
  } as const,
  leadsTo: {
    "screen/library-app.loan": (params: { loan: string | number }): string => `/loans/${params.loan}`,
    "screen/library-app.place-hold": (): string => "/holds/new",
    "screen/library-app.shelf-check": (): string => "/shelf-check",
  } as const,
} as const;

export type LoansRefusals = RefusalUnionFor<typeof libraryAppLoansContract>;
