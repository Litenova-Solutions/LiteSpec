// The query behind the __PROJECT__ check-ins list: the generated key the
// list loader prefetches and the list page reads back. A signed-out reader
// gets SignInRequiredError, so the page shows its failure state instead of
// rows.
import { listCheckIns, listCheckInsQueryKey } from "@__SCOPE__/api";
import { problemStatus, SignInRequiredError } from "../../sign-in-required.ts";

export function listCheckInsQueryOptions(fetchFn?: typeof fetch) {
  return {
    queryKey: listCheckInsQueryKey(),
    queryFn: () => loadCheckIns(fetchFn),
  };
}

export async function loadCheckIns(fetchFn: typeof fetch = fetch) {
  try {
    return await listCheckIns({ fetch: fetchFn, throwOnError: true });
  } catch (error) {
    if (problemStatus(error) === 401) {
      throw new SignInRequiredError();
    }
    throw error instanceof Error ? error : new Error("The check-ins could not be read.");
  }
}
