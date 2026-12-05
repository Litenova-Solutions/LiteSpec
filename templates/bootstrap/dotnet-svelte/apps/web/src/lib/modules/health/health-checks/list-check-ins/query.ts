// The query behind the __PROJECT__ check-ins list: one key the list loader
// prefetches and the list page reads back. A signed-out reader gets
// SignInRequiredError, so the page shows its failure state instead of rows.
import { listCheckIns } from "@__SCOPE__/api";
import { SignInRequiredError } from "../../sign-in-required.ts";

export const listCheckInsQueryKey = ["health", "check-ins"] as const;

export function listCheckInsQueryOptions() {
  return {
    queryKey: listCheckInsQueryKey,
    queryFn: () => loadCheckIns(),
  };
}

export async function loadCheckIns(fetchFn: typeof fetch = fetch) {
  const result = await listCheckIns({ fetchFn });
  if (result.response.status === 401) {
    throw new SignInRequiredError();
  }
  if (result.data === undefined) {
    throw result.error ?? new Error("The check-ins could not be read.");
  }
  return result.data;
}
