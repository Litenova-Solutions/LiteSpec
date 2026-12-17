// The query behind the __PROJECT__ check-in record: the generated key per
// check-in the record loader prefetches and the record page reads back. An
// unknown identifier reads back as null, so the page shows its missing
// state, and a signed-out reader gets SignInRequiredError.
import { readCheckIn, readCheckInQueryKey } from "@__SCOPE__/api";
import { problemStatus, SignInRequiredError } from "../../sign-in-required.ts";

export function readCheckInQueryOptions(input: { checkInId: string; fetchFn?: typeof fetch }) {
  return {
    queryKey: readCheckInQueryKey({ path: { checkInId: input.checkInId } }),
    queryFn: () => loadCheckIn(input.checkInId, input.fetchFn),
  };
}

export async function loadCheckIn(checkInId: string, fetchFn: typeof fetch = fetch) {
  try {
    return await readCheckIn({ path: { checkInId }, fetch: fetchFn, throwOnError: true });
  } catch (error) {
    if (problemStatus(error) === 401) {
      throw new SignInRequiredError();
    }
    if (problemStatus(error) === 404) {
      return null;
    }
    throw error instanceof Error ? error : new Error(`The check-in ${checkInId} could not be read.`);
  }
}
