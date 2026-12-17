// The command behind the __PROJECT__ check-in record action: posts the note
// the visitor wrote and reads back the recorded check-in. A signed-out reader
// gets SignInRequiredError, so the caller shows its failure state instead.
import { recordCheckIn as recordCheckInOperation } from "@__SCOPE__/api";
import { problemStatus, SignInRequiredError } from "../../sign-in-required.ts";
import type { RecordCheckInResult } from "./types.ts";

export async function recordCheckIn(note: string | undefined, fetchFn: typeof fetch = fetch): Promise<RecordCheckInResult> {
  try {
    const result = await recordCheckInOperation({ body: { note }, fetch: fetchFn, throwOnError: true });
    return { checkInId: result.checkInId, state: result.state };
  } catch (error) {
    if (problemStatus(error) === 401) {
      throw new SignInRequiredError();
    }
    throw error instanceof Error ? error : new Error("The check-in could not be recorded.");
  }
}
