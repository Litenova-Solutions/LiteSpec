import { refreshSession } from "#lib/app/session.ts";

export async function load(): Promise<unknown> {
  return refreshSession();
}
