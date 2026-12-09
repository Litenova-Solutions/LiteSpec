// One registry item document per item in registry/registry.json, at
// /<version>/r/<name>.json, with every file content inlined. The index name
// stays with r/index.json.ts, so no item publishes at that URL.
import type { APIRoute, GetStaticPaths } from "astro";
import { loadRegistry, loadRegistryItem, registryIndexName } from "../../../lib/registry";
import { version } from "../../../lib/spec";

export const getStaticPaths = (() =>
  loadRegistry()
    .items.filter((item) => item.name !== registryIndexName)
    .map((item) => ({ params: { version, name: item.name } }))) satisfies GetStaticPaths;

export const GET: APIRoute = ({ params }) => {
  if (!params.name || params.name === registryIndexName) {
    return new Response("Not found", { status: 404 });
  }
  const item = loadRegistryItem(params.name);
  if (!item) return new Response("Not found", { status: 404 });
  return new Response(`${JSON.stringify(item, null, 2)}\n`, {
    headers: { "Content-Type": "application/json" },
  });
};
