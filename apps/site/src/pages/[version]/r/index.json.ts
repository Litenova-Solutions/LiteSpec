// The registry index at /<version>/r/index.json: every item in
// registry/registry.json with the URL of its per-item document.
import type { APIRoute, GetStaticPaths } from "astro";
import { loadRegistryIndex } from "../../../lib/registry";
import { version } from "../../../lib/spec";

export const getStaticPaths = (() => [{ params: { version } }]) satisfies GetStaticPaths;

export const GET: APIRoute = () =>
  new Response(`${JSON.stringify(loadRegistryIndex(), null, 2)}\n`, {
    headers: { "Content-Type": "application/json" },
  });
