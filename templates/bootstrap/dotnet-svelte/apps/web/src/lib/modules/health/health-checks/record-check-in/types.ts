// The values of the __PROJECT__ record check-in command: the recorded
// check-in the API returns, shaped for the caller without HTTP details.
export type RecordCheckInResult = {
  checkInId: string;
  state: string;
};
