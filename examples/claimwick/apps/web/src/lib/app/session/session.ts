// The per-request session of the Claimwick web frontend. Shared state that
// varies by request lives in Svelte context for its tree, so two open record
// pages keep separate values and no module-level state leaks across requests.
import { getContext, setContext } from "svelte";

export type Session = {
  workspaceId: string | null;
};

const sessionKey = Symbol("claimwick.session");

export function setSessionContext(session: Session): void {
  setContext(sessionKey, session);
}

export function getSessionContext(): Session {
  const session = getContext<Session | undefined>(sessionKey);
  return session ?? { workspaceId: null };
}
