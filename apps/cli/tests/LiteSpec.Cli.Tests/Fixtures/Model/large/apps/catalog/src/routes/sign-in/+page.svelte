<script module lang="ts">
  import type { LiteSpecMark } from "$lib/app/litespec-records";

  export const litespec = { implements: "screen/library-app.sign-in" } as const satisfies LiteSpecMark;
</script>

<script>
  let email = '';
  let password = '';
</script>

<h1>Sign in</h1>
<form>
  <label>Email <input type="email" bind:value={email} /></label>
  <label>Password <input type="password" bind:value={password} /></label>
  <button type="submit">Sign in</button>
  <button type="button">Send reset link</button>
</form>
