<script lang="ts">
  import { Button } from '#lib/components/ui/button/index.js';
  import ArrowLeftIcon from '@lucide/svelte/icons/arrow-left';
  import { cn } from '#lib/utils.js';
  import type { Snippet } from 'svelte';
  import PageFrame from './PageFrame.svelte';
  import type { PageFrameState } from './PageFrame.svelte';

  let {
    title,
    description,
    backHref,
    backLabel = 'Back',
    state = 'ready',
    width = 'default',
    actions,
    badge,
    tabs,
    emptyTitle = 'Nothing here yet',
    emptyDescription,
    emptyAction,
    errorTitle = 'Something went wrong',
    errorMessage = null,
    errorTraceId = null,
    onRetry,
    retryLabel = 'Try again',
    guardTitle = 'Not available',
    guardDescription = 'This page is not available right now.',
    guardActionHref,
    guardActionLabel = 'Back to home',
    summary,
    listLabel,
    detailLabel,
    narrowView = $bindable<'list' | 'detail'>('list'),
    onBackToList,
    backToListLabel = 'Back to list',
    emptyDetailText = 'Select an item to see its details.',
    hasDetail = true,
    ratio = 'split-5-7',
    stickyDetail = true,
    list,
    detail,
    detailFooter,
    class: className = ''
  }: {
    title: string;
    description?: string;
    backHref?: string;
    backLabel?: string;
    state?: PageFrameState;
    width?: 'default' | 'narrow' | 'wide';
    actions?: Snippet;
    badge?: Snippet;
    tabs?: Snippet;
    emptyTitle?: string;
    emptyDescription?: string;
    emptyAction?: Snippet;
    errorTitle?: string;
    errorMessage?: string | null;
    errorTraceId?: string | null;
    onRetry?: () => void;
    retryLabel?: string;
    guardTitle?: string;
    guardDescription?: string;
    guardActionHref?: string;
    guardActionLabel?: string;
    summary?: Snippet;
    listLabel: string;
    detailLabel: string;
    narrowView?: 'list' | 'detail';
    onBackToList?: () => void;
    backToListLabel?: string;
    emptyDetailText?: string;
    hasDetail?: boolean;
    ratio?: 'split-5-7' | 'split-4-8';
    stickyDetail?: boolean;
    list?: Snippet;
    detail?: Snippet;
    detailFooter?: Snippet;
    class?: string;
  } = $props();

  function handleBackToList() {
    narrowView = 'list';
    onBackToList?.();
  }
</script>

<div class={cn('@container w-full min-w-0', className)}>
  <PageFrame
    {title}
    {description}
    {backHref}
    {backLabel}
    {state}
    {width}
    {actions}
    {badge}
    {tabs}
    {emptyTitle}
    {emptyDescription}
    {emptyAction}
    {errorTitle}
    {errorMessage}
    {errorTraceId}
    {onRetry}
    {retryLabel}
    {guardTitle}
    {guardDescription}
    {guardActionHref}
    {guardActionLabel}
  >
    <div class="space-y-4">
      {@render summary?.()}
      <div
        class={cn(
          hasDetail
            ? ratio === 'split-4-8'
              ? 'grid items-start gap-5 @2xl:grid-cols-[minmax(16rem,4fr)_minmax(0,8fr)]'
              : 'grid items-start gap-5 @2xl:grid-cols-[minmax(18rem,5fr)_minmax(0,7fr)]'
            : 'grid items-start gap-5'
        )}
      >
        <section
          aria-label={listLabel}
          class={cn('min-w-0', hasDetail && narrowView === 'detail' && 'hidden @2xl:block')}
        >
          {@render list?.()}
        </section>
        {#if hasDetail}
          <section
            aria-label={detailLabel}
            class={cn(
              'min-w-0',
              stickyDetail && '@2xl:sticky @2xl:top-16',
              narrowView === 'list' && 'hidden @2xl:block'
            )}
          >
            <div class="mb-3 @2xl:hidden">
              <Button variant="ghost" size="sm" onclick={handleBackToList}>
                <ArrowLeftIcon class="size-4" aria-hidden="true" />
                {backToListLabel}
              </Button>
            </div>
            {#if detail}
              {@render detail()}
            {:else}
              <p class="text-sm text-muted-foreground break-words">{emptyDetailText}</p>
            {/if}
            {@render detailFooter?.()}
          </section>
        {/if}
      </div>
    </div>
  </PageFrame>
</div>
