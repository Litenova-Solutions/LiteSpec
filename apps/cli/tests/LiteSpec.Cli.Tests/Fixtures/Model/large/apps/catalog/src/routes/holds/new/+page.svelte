<script module lang="ts">
  import type { LiteSpecMark } from "$lib/app/litespec-records";

  export const litespec = { implements: "screen/library-app.place-hold" } as const satisfies LiteSpecMark;
</script>

<script>
  import { placeHold } from '@fixture/api';

  let copyId = '';

  async function place() {
    await placeHold({ copyId });
  }
</script>

<h1>Place hold</h1>
<label>Copy <input bind:value={copyId} /></label>
<button on:click={place}>Place hold</button>
