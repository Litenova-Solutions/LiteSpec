// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.place-hold */
import type { RefusalUnionFor } from "./shared.generated";

export const libraryAppPlaceHoldContract = {
  id: "screen/library-app.place-hold",
  route: "/holds/new",
  archetype: "wizard",
  template: "WizardPage",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/holds/new",
  offers: ["use-case/lending.place-hold"] as const,
  permissions: ["permission/place-hold"] as const,
  states: ["refused"] as const,
  operations: {
    "use-case/lending.place-hold": {
      operationId: "PlaceHold",
      kind: "command",
      refusals: ["authorization.forbidden", "lending.hold-already-waiting", "not-found"] as const,
    },
  } as const,
  form: {
    command: "use-case/lending.place-hold",
    fields: [
      { name: "copyId", kind: "id", required: true, identifies: "aggregate/lending.copy" },
    ] as const,
  } as const,
  forms: [
    {
      command: "use-case/lending.place-hold",
      fields: [
        { name: "copyId", kind: "id", required: true, identifies: "aggregate/lending.copy" },
      ] as const,
    },
  ] as const,
  leadsTo: {
    "screen/library-app.loans": (): string => "/loans",
  } as const,
} as const;

export type PlaceHoldFormField = typeof libraryAppPlaceHoldContract["form"]["fields"][number]["name"];
export type PlaceHoldRefusals = RefusalUnionFor<typeof libraryAppPlaceHoldContract>;
