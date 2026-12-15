// The command behind the __PROJECT__ check-in record action: posts the note
// the visitor wrote and reads back the recorded check-in. A signed-out reader
// gets SignInRequiredError, so the caller shows its failure state instead.
import { recordCheckIn as recordCheckInOperation } from "@__SCOPE__/api";
import { SignInRequiredError } from "../../sign-in-required.ts";
import type { RecordCheckInResult } from "./types.ts";

export async function recordCheckIn(note: string | undefined, fetchFn: typeof fetch = fetch): Promise<RecordCheckInResult> {
  const result = await recordCheckInOperation({ body: { note }, fetchFn });
  if (result.response.status === 401) {
    throw new SignInRequiredError();
  }
  if (result.data === undefined) {
    throw result.error ?? new Error("The check-in could not be recorded.");
  }
  return { checkInId: result.data.checkInId, state: result.data.state };
}
