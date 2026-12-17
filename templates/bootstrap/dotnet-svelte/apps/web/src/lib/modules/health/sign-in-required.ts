// The error a Health query throws when the API answers 401: the reader is
// signed out, so the page asks for a sign-in instead of showing a failure.
export class SignInRequiredError extends Error {
  constructor() {
    super("Sign in to read check-ins.");
    this.name = "SignInRequiredError";
  }
}

/**
 * Reads the HTTP status of one thrown API problem, when the thrown value
 * carries one.
 * @param error the value a generated SDK call threw.
 */
export function problemStatus(error: unknown): number | undefined {
  if (error === null || typeof error !== "object") {
    return undefined;
  }
  const status = (error as { status?: unknown }).status;
  return typeof status === "number" ? status : undefined;
}
