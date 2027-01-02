<script module lang="ts">
  import type { LiteSpecMark } from "#lib/app/litespec-records.ts";

  export const litespec = { implements: "screen/web.sign-in" } as const satisfies LiteSpecMark;
</script>

<script>
  import { goto } from "$app/navigation"; import { expensesQueryKey } from "#lib/modules/spending/list-expenses/client.ts";

  const dynamicTarget = "/auth/login"; const cacheKey = expensesQueryKey;

  function startLogin(next: string) {
    window.location.href = "/auth/login?next=/home";
    goto("/auth/login");
    window.location = "/auth/logout";
    goto(`/auth/callback?code=${next}`);
    goto(dynamicTarget);
  }
</script>

<h1>Sign in</h1>
<a href="/auth/login">Sign in with the host</a>
<a href={dynamicTarget}>Dynamic target</a>
<form action="/auth/login">
  <button type="submit">Go</button>
</form>
<Button variant="outline" href={`/auth/login?next=/home`}>Sign in</Button>
