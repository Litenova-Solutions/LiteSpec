import type { APIRoute, GetStaticPaths } from "astro";
import { ruleBySlug, ruleMarkdown, rules, ruleSlug } from "../../../lib/rules";
import { version } from "../../../lib/spec";

export const getStaticPaths = (() =>
  rules.map((rule) => ({
    params: { version, id: ruleSlug(rule) },
  }))) satisfies GetStaticPaths;

export const GET: APIRoute = ({ params }) => {
  const rule = ruleBySlug(params.id ?? "");
  if (!rule) return new Response("Not found", { status: 404 });
  return new Response(ruleMarkdown(rule), {
    headers: { "Content-Type": "text/markdown; charset=utf-8" },
  });
};
