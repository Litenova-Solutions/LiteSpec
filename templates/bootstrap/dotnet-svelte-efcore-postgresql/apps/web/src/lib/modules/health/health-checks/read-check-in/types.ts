// The record behind the __PROJECT__ check-in record page: the stored
// check-in shaped for the page template. The state is the stored token; the
// route words it from the dictionary, so this file holds no copy.
import type { ReadCheckInResponse } from "@__SCOPE__/api";

export type ReadCheckInRecord = {
  checkInId: string;
  recordedAt: string;
  note: string;
  state: string;
};

export function toReadCheckInRecord(checkIn: ReadCheckInResponse): ReadCheckInRecord {
  return {
    checkInId: checkIn.checkInId,
    recordedAt: checkIn.recordedAt,
    note: checkIn.note ?? "-",
    state: checkIn.state,
  };
}
