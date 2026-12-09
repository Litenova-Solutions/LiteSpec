import type { LayoutLoad } from "./$types";
import { createAppQueryClient } from "#lib/app/api/client.ts";

export const load: LayoutLoad = async () => {
  return { queryClient: createAppQueryClient() };
};
