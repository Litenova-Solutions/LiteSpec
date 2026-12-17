// The check-in record view of the __PROJECT__ web app: the page state the
// record screen draws, decided from the query readback alone so the rule
// stays testable outside the component.

/** The states the check-in record page draws. */
export type RecordPageState = "loading" | "forbidden" | "error" | "not-found" | "ready";

/**
 * The page state of the check-in record: loading while the read runs, the
 * sign-in refusal while the reader is signed out, the error state on any
 * other failure, the missing state when no record came back, and ready
 * with a record in hand.
 * @param readback whether the read is pending, refused for sign-in, or
 * failed, and whether a record came back.
 * @returns the state the record page draws.
 */
export function recordPageStateOf(readback: {
  pending: boolean;
  forbidden: boolean;
  error: boolean;
  hasRecord: boolean;
}): RecordPageState {
  if (readback.pending) {
    return "loading";
  }
  if (readback.forbidden) {
    return "forbidden";
  }
  if (readback.error) {
    return "error";
  }
  return readback.hasRecord ? "ready" : "not-found";
}
