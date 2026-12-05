// The query behind the __PROJECT__ check-in record: one key per check-in
// the record loader prefetches and the record page reads back. An unknown
// identifier reads back as null, so the page shows its missing state, and
// a signed-out reader gets SignInRequiredError.
import { readCheckIn } from "@__SCOPE__/api";
import { SignInRequiredError } from "../../sign-in-required.ts";

export const readCheckInQueryKey = ["health", "check-in"] as const;

export function readCheckInQueryOptions(input: { checkInId: string }) {
  return {
    queryKey: [...readCheckInQueryKey, input.checkInId] as const,
    queryFn: () => loadCheckIn(input.checkInId),
  };
}

export async function loadCheckIn(checkInId: string, fetchFn: typeof fetch = fetch) {
  const result = await readCheckIn({ path: { checkInId }, fetchFn });
  if (result.response.status === 401) {
    throw new SignInRequiredError();
  }
  if (result.response.status === 404) {
    return null;
  }
  if (result.data === undefined) {
    throw result.error ?? new Error(`The check-in ${checkInId} could not be read.`);
  }
  return result.data;
}
