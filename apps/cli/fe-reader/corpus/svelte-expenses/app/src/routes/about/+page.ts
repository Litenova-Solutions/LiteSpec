import { goto } from "$app/navigation";
import { resolve } from "#lib/app/preference-paths.ts";

export async function load(): Promise<unknown> {
  goto(resolve("/account/preferences"));
  return {};
}
