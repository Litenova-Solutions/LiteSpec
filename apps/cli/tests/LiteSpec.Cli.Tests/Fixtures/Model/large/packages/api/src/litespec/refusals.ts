// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const refusals = [
  "lending.copy-already-registered",
  "lending.copy-not-available",
  "lending.copy-on-loan",
  "lending.extension-refused",
  "lending.hold-already-waiting",
  "lending.hold-not-waiting",
  "lending.loan-not-active",
] as const;
export type RefusalCode = (typeof refusals)[number];
export const refusalMeanings: Record<RefusalCode, string> = {
  "lending.copy-already-registered": "The copy is already registered.",
  "lending.copy-not-available": "The copy is on loan or on hold for another reader.",
  "lending.copy-on-loan": "The copy is on loan.",
  "lending.extension-refused": "The loan is not due within the extension window.",
  "lending.hold-already-waiting": "The copy already has a hold waiting for this reader.",
  "lending.hold-not-waiting": "The hold is no longer waiting.",
  "lending.loan-not-active": "The loan is already returned.",
};
export type BorrowCopyRefusalCode = "lending.copy-not-available";
export type BorrowCopyRefusalMessages = Record<BorrowCopyRefusalCode, string>;
export const borrowCopyRefusals = {
  "en": {
    "lending.copy-not-available": "This copy is not available, so it cannot be lent now.",
  },
} as const satisfies Record<"en", BorrowCopyRefusalMessages>;
export type CancelHoldRefusalCode = "lending.hold-not-waiting";
export type CancelHoldRefusalMessages = Record<CancelHoldRefusalCode, string>;
export const cancelHoldRefusals = {
  "en": {
    "lending.hold-not-waiting": "This hold has already left the queue, so there is nothing to cancel.",
  },
} as const satisfies Record<"en", CancelHoldRefusalMessages>;
export type ExtendLoanRefusalCode = "lending.extension-refused";
export type ExtendLoanRefusalMessages = Record<ExtendLoanRefusalCode, string>;
export const extendLoanRefusals = {
  "en": {
    "lending.extension-refused": "This loan is past its due date, so it cannot be extended.",
  },
} as const satisfies Record<"en", ExtendLoanRefusalMessages>;
export type PlaceHoldRefusalCode = "lending.hold-already-waiting";
export type PlaceHoldRefusalMessages = Record<PlaceHoldRefusalCode, string>;
export const placeHoldRefusals = {
  "en": {
    "lending.hold-already-waiting": "You already have a hold waiting for this copy.",
  },
} as const satisfies Record<"en", PlaceHoldRefusalMessages>;
export type RegisterCopyRefusalCode = "lending.copy-already-registered";
export type RegisterCopyRefusalMessages = Record<RegisterCopyRefusalCode, string>;
export const registerCopyRefusals = {
  "en": {
    "lending.copy-already-registered": "This copy is already registered, so it cannot be registered again.",
  },
} as const satisfies Record<"en", RegisterCopyRefusalMessages>;
export type RetireCopyRefusalCode = "lending.copy-on-loan";
export type RetireCopyRefusalMessages = Record<RetireCopyRefusalCode, string>;
export const retireCopyRefusals = {
  "en": {
    "lending.copy-on-loan": "This copy is on loan, so it cannot be retired until it is returned.",
  },
} as const satisfies Record<"en", RetireCopyRefusalMessages>;
export type ReturnCopyRefusalCode = "lending.loan-not-active";
export type ReturnCopyRefusalMessages = Record<ReturnCopyRefusalCode, string>;
export const returnCopyRefusals = {
  "en": {
    "lending.loan-not-active": "This loan is already returned, so there is nothing to return.",
  },
} as const satisfies Record<"en", ReturnCopyRefusalMessages>;
export const useCaseRefusals = {
  "use-case/lending.borrow-copy": borrowCopyRefusals,
  "use-case/lending.cancel-hold": cancelHoldRefusals,
  "use-case/lending.extend-loan": extendLoanRefusals,
  "use-case/lending.place-hold": placeHoldRefusals,
  "use-case/lending.register-copy": registerCopyRefusals,
  "use-case/lending.retire-copy": retireCopyRefusals,
  "use-case/lending.return-copy": returnCopyRefusals,
} as const;
