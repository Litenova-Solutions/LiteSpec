// The check-in states of the __PROJECT__ product: the stored state tokens
// a check-in carries, beside the tone each state draws with. Screens read
// their state words from the locale dictionary and their tones from here,
// so the stored token keeps one home.

/** A stored check-in state token. */
export type CheckInState = "recorded";

/** Every stored check-in state token, in record order. */
export const checkInStates: readonly CheckInState[] = ["recorded"];

/**
 * Whether a stored token names a known check-in state.
 * @param state the stored token as read.
 * @returns true when the token is a known state.
 */
export function isCheckInState(state: string): state is CheckInState {
  for (const known of checkInStates) {
    if (known === state) {
      return true;
    }
  }
  return false;
}

/**
 * The display tone of a stored check-in state: a recorded check-in draws
 * with the info tone, and any other token stays neutral.
 * @param state the stored token as read.
 * @returns the status tone name for the token.
 */
export function checkInStateTone(state: string): "info" | "neutral" {
  return state === "recorded" ? "info" : "neutral";
}
