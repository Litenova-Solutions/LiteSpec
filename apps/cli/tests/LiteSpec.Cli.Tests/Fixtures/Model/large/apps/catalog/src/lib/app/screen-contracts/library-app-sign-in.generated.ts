// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.sign-in */
export const libraryAppSignInContract = {
  id: "screen/library-app.sign-in",
  route: "/sign-in",
  archetype: "auth",
  template: "AuthPage",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/sign-in",
  offers: [] as const,
  permissions: [] as const,
  states: ["refused"] as const,
  operations: {} as const,
  leadsTo: {
    "screen/library-app.loans": (): string => "/loans",
  } as const,
} as const;
