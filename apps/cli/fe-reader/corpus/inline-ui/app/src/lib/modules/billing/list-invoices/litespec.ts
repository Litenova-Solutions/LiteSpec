import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

export const litespec = { implements: "use-case/billing.list-invoices" } as const satisfies LiteSpecMark;
