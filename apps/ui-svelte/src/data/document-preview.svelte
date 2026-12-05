<script lang="ts">
  // The document preview of the LiteSpec shared UI package: the viewer for one
  // attached file such as a Claimwick receipt photo, an image or a PDF given
  // by URL with its media type. Zoom in, zoom out and fit scale the drawing
  // inside its region; a type the viewer cannot draw shows the file name as an
  // open-in-new-tab link instead.
  import type { Href, Label } from "../types";

  type Props = {
    src: Href;
    mediaType: string;
    fileName: Label;
    alt: Label;
    zoomInLabel: Label;
    zoomOutLabel: Label;
    fitLabel: Label;
  };

  let { src, mediaType, fileName, alt, zoomInLabel, zoomOutLabel, fitLabel }: Props = $props();

  const ZOOMS = [50, 75, 100, 150, 200, 300];
  const FIT_STEP = 2;
  let step = $state(FIT_STEP);

  const kind = $derived(mediaType.split(";")[0]?.trim().toLowerCase() ?? "");
  const isImage = $derived(kind.startsWith("image/"));
  const isPdf = $derived(kind === "application/pdf");
  const zoom = $derived(ZOOMS[step] ?? 100);

  function zoomIn(): void {
    step = Math.min(ZOOMS.length - 1, step + 1);
  }

  function zoomOut(): void {
    step = Math.max(0, step - 1);
  }

  function fit(): void {
    step = FIT_STEP;
  }

  const commandClass =
    "inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium text-muted-foreground outline-none hover:bg-secondary/80 hover:text-secondary-foreground focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50";
</script>

<div class="grid gap-2">
  <div class="flex flex-wrap gap-2">
    <button type="button" onclick={zoomOut} disabled={step === 0} class={commandClass}>{zoomOutLabel}</button>
    <button type="button" onclick={zoomIn} disabled={step === ZOOMS.length - 1} class={commandClass}>{zoomInLabel}</button>
    <button type="button" onclick={fit} disabled={step === FIT_STEP} class={commandClass}>{fitLabel}</button>
  </div>
  {#if isImage}
    <div class="overflow-auto rounded-md border border-input bg-background" role="region" aria-label={fileName}>
      <img {src} {alt} style:width={`${zoom}%`} class="block max-w-none" />
    </div>
  {:else if isPdf}
    <div class="overflow-auto rounded-md border border-input bg-background" role="region" aria-label={fileName}>
      <iframe src={src} title={fileName} style:width={`${zoom}%`} class="block h-96 w-full max-w-none"></iframe>
    </div>
  {:else}
    <p class="text-sm text-muted-foreground">
      <a
        href={src}
        target="_blank"
        rel="noreferrer"
        class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        {fileName}
      </a>
    </p>
  {/if}
</div>
