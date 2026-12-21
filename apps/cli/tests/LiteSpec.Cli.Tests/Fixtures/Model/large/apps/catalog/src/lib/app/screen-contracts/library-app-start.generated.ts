// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.start */
export const libraryAppStartContract = {
  id: "screen/library-app.start",
  route: "/",
  archetype: "landing",
  template: "LandingPage",
  shell: null,
  transport: "api-client",
  offlineCapable: false,
  searchParameters: [] as const,
  href: (): string => "/",
  offers: [] as const,
  permissions: [] as const,
  states: [] as const,
  operations: {} as const,
  leadsTo: {
    "screen/library-app.sign-in": (): string => "/sign-in",
  } as const,
} as const;
