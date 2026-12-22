<script module lang="ts">
  import type { LiteSpecMark } from "$lib/app/litespec-records";

  export const litespec = { implements: "screen/library-app.shelf-check" } as const satisfies LiteSpecMark;
</script>

<script>
  import { registerCopy, retireCopy } from '@fixture/api';

  let copyId = '';

  async function register() {
    await registerCopy({ copyId });
  }

  async function retire() {
    await retireCopy({ copyId });
  }
</script>

<h1>Shelf check</h1>
<label>Scanned copy <input bind:value={copyId} /></label>
<button on:click={register}>Register copy</button>
<button on:click={retire}>Retire copy</button>
