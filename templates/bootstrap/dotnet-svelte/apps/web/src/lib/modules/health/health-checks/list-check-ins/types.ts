// The rows of the __PROJECT__ check-ins list: one display row per stored
// check-in, newest first. The state is the stored token; the route words it
// from the dictionary, so this file holds no copy.
import type { ListCheckInsResponseCheckInRow } from "@__SCOPE__/api";

export type ListCheckInsRow = {
  checkInId: string;
  recordedAt: string;
  note: string;
  state: string;
};

export function toListCheckInsRows(checkIns: ListCheckInsResponseCheckInRow[]): ListCheckInsRow[] {
  return checkIns.map((checkIn) => ({
    checkInId: checkIn.checkInId,
    recordedAt: checkIn.recordedAt,
    note: checkIn.note ?? "-",
    state: checkIn.state,
  }));
}
