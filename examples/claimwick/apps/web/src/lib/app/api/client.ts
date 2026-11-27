// The shared query client of the Claimwick web frontend: the root layout
// builds one client per request and passes it to its routes.
import { browser } from "$app/environment";
import { QueryClient } from "@tanstack/svelte-query";

export function createAppQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: { queries: { enabled: browser, staleTime: 60_000 } },
  });
}
