<script lang="ts">
  // The text link of the LiteSpec shared UI package: the one way a page moves
  // the reader to another address, with the shared focus state. A button runs
  // an action on the page; this moves the reader off it, such as to a receipt.
  import type { Href, Label } from "../types";

  type Props = {
    label: Label;
    href: Href;
    external?: boolean | undefined;
  };

  let { label, href, external = false }: Props = $props();
</script>

<a
  {href}
  rel={external ? "noreferrer" : undefined}
  target={external ? "_blank" : undefined}
  class="w-fit underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
>
  {label}
</a>
