// The per-request session of the Claimwick web frontend. Shared state that
// varies by request lives in Svelte context for its tree, so two open record
// pages keep separate values and no module-level state leaks across requests.
// The manager is the signed-in manager whose reminder preference the settings
// page changes; it is null until the session carries a signed-in manager.
import { getContext, setContext } from "svelte";

type Session = {
  workspaceId: string | null;
  managerId: string | null;
};

const sessionKey = Symbol("claimwick.session");

export function setSessionContext(session: Session): void {
  setContext(sessionKey, session);
}

export function getSessionContext(): Session {
  return getContext<Session>(sessionKey);
}
