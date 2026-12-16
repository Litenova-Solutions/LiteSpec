// The query keys and options of the __PROJECT__ API client: hand-written
// beside the generated operations, so loads prefetch and pages read back
// through the same cache entries. Regenerate the operations with
// pnpm --filter @__SCOPE__/api api:codegen; this file stays by hand.
import { listCheckIns, readCheckIn, recordCheckIn } from "./generated/sdk.gen.ts";
import type { RecordCheckInData } from "./generated/types.gen.ts";

export const listCheckInsQueryKey = () => ["@__SCOPE__/api", "listCheckIns"] as const;

export const listCheckInsOptions = (fetchFn?: typeof fetch) => ({
  queryKey: listCheckInsQueryKey(),
  queryFn: () => listCheckIns({ throwOnError: true, fetchFn }),
});

export const readCheckInQueryKey = (checkInId: string) =>
  ["@__SCOPE__/api", "readCheckIn", checkInId] as const;

export const readCheckInOptions = (checkInId: string, fetchFn?: typeof fetch) => ({
  queryKey: readCheckInQueryKey(checkInId),
  queryFn: () => readCheckIn({ path: { checkInId }, throwOnError: true, fetchFn }),
});

export const recordCheckInOptions = (fetchFn?: typeof fetch) => ({
  mutationFn: (body: RecordCheckInData["body"]) =>
    recordCheckIn({ body, throwOnError: true, fetchFn }),
});
