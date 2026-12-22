// The typed entry point of the __PROJECT__ API client: the generated
// operations, their types, the query keys the routes prefetch with, and
// the transport the routes call. The SDK returns response data only, so a
// call resolves to its response body and throws the problem on failure.
export { client } from "./generated/client.gen.ts";
export {
  listCheckIns,
  listCheckInsOptions,
  listCheckInsQueryKey,
  readCheckIn,
  readCheckInOptions,
  readCheckInQueryKey,
  recordCheckIn,
  recordCheckInMutation,
} from "./generated/sdk.gen.ts";
export type {
  ListCheckInsResponseCheckInRow,
  ListCheckInsResponse,
  ReadCheckInData,
  ReadCheckInResponse,
  RecordCheckInData,
  RecordCheckInResponse,
} from "./generated/types.gen.ts";
