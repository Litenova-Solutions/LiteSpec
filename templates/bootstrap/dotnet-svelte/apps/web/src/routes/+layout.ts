import { QueryClient } from "@tanstack/svelte-query";
import type { LayoutLoad } from "./$types";

// The query client of the __PROJECT__ web app: every route reads with
// svelte-query against it, and each write invalidates the keys it changed.
// A read that fails is not retried, as in the loaders, so the page shows
// its problem state at once and the reader tries again by reloading.
export const load: LayoutLoad = async () => {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { staleTime: 60_000, retry: false } },
  });
  return { queryClient };
};
