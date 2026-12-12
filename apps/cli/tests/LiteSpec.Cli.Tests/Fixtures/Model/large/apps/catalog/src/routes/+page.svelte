<script module lang="ts">
  import type { LiteSpecMark } from "$lib/app/litespec-records";

  export const litespec = { implements: "screen/library-app.start" } as const satisfies LiteSpecMark;
</script>

<script>
  function signIn() {
    window.location.assign('/sign-in');
  }
</script>

<h1>Library</h1>
<button on:click={signIn}>Sign in</button>
