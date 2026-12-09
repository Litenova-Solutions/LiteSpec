// The rows of the __PROJECT__ check-ins list: one display row per stored
// check-in, newest first. The table draws the recorded moment and the state
// badge itself, so the route never formats a date or a state word.
import type { StatusTone } from "#lib/components/blocks/StatusBadge.svelte";
import type { CheckInRow } from "@__SCOPE__/api";

export interface CheckInState {
  label: string;
  tone: StatusTone;
}

export type ListCheckInsRow = {
  checkInId: string;
  recordedAt: string;
  note: string;
  state: CheckInState;
};

export function toListCheckInsRows(checkIns: CheckInRow[]): ListCheckInsRow[] {
  return checkIns.map((checkIn) => ({
    checkInId: checkIn.checkInId,
    recordedAt: checkIn.recordedAt,
    note: checkIn.note ?? "-",
    state: toCheckInState(checkIn.state),
  }));
}

export function toCheckInState(state: string): CheckInState {
  if (state === "recorded") {
    return { label: "Recorded", tone: "info" };
  }
  return { label: state, tone: "neutral" };
}
