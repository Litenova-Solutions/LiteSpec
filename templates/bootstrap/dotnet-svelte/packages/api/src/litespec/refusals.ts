// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const refusals = [
  "health.check-in-unknown",
] as const;
export type RefusalCode = (typeof refusals)[number];
export const refusalMeanings: Record<RefusalCode, string> = {
  "health.check-in-unknown": "The check-in the caller named is unknown.",
};
export type ReadCheckInRefusalCode = "health.check-in-unknown";
export type ReadCheckInRefusalMessages = Record<ReadCheckInRefusalCode, string>;
export const readCheckInRefusals = {
  "en": {
    "health.check-in-unknown": "The check-in is unknown.",
  },
  "nl": {
    "health.check-in-unknown": "De check-in is onbekend.",
  },
} as const satisfies Record<"en" | "nl", ReadCheckInRefusalMessages>;
export const useCaseRefusals = {
  "use-case/health.read-check-in": readCheckInRefusals,
} as const;
