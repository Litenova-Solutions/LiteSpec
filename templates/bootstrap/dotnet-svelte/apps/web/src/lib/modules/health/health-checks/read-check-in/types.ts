// The record behind the __PROJECT__ check-in record page: the stored
// check-in shaped for the record page, with its state badge. The route adds
// the field labels from the dictionary; this file carries only the values.
import type { ReadCheckInResponse } from "@__SCOPE__/api";
import { toCheckInState } from "../list-check-ins/types.ts";
import type { CheckInState } from "../list-check-ins/types.ts";

export type ReadCheckInRecord = {
  checkInId: string;
  recordedAt: string;
  note: string;
  state: CheckInState;
};

export function toReadCheckInRecord(checkIn: ReadCheckInResponse): ReadCheckInRecord {
  return {
    checkInId: checkIn.checkInId,
    recordedAt: checkIn.recordedAt,
    note: checkIn.note ?? "-",
    state: toCheckInState(checkIn.state),
  };
}
