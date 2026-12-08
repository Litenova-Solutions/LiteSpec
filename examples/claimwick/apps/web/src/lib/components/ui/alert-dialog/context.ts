import { getContext, setContext } from "svelte";

interface AlertDialogState {
  readonly open: boolean;
  requestClose: () => void;
}

const key = "claimwick.alert-dialog";

export function setAlertDialogState(state: AlertDialogState): void {
  setContext(key, state);
}

export function getAlertDialogState(): AlertDialogState {
  return getContext<AlertDialogState>(key);
}
