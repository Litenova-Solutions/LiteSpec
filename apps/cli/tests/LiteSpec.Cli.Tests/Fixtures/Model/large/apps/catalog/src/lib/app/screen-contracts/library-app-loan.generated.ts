// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.loan */
import type { RefusalUnionFor, TemplateValue } from "./shared.generated";

export const libraryAppLoanContract = {
  id: "screen/library-app.loan",
  route: "/loans/{loan}",
  archetype: "detail",
  template: "DetailPage",
  shell: "DetailScreenShell",
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (params: { loan: string | number }): string => `/loans/${params.loan}`,
  offers: ["use-case/lending.read-loan"] as const,
  permissions: ["permission/read-loans"] as const,
  states: ["loading", "not-found", "error"] as const,
  operations: {
    "use-case/lending.read-loan": {
      operationId: "ReadLoan",
      kind: "query",
      refusals: ["authorization.forbidden", "not-found"] as const,
      queryKey: ["lending", "read-loan"] as const,
    },
  } as const,
  detail: {
    read: "use-case/lending.read-loan",
    identity: "loan",
    facts: [
      { name: "loan", kind: "id" },
      { name: "copy", kind: "id" },
      { name: "reader", kind: "text" },
      { name: "dueDate", kind: "date" },
    ] as const,
  } as const,
  leadsTo: {} as const,
} as const;

export type LoanDetail = Record<typeof libraryAppLoanContract["detail"]["facts"][number]["name"], TemplateValue>;
export type LoanRefusals = RefusalUnionFor<typeof libraryAppLoanContract>;
