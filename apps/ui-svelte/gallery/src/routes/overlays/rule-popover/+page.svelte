<script lang="ts">
  // The gallery rule popover page: the info-blue question mark beside the
  // Claimwick per-diem total, opening the rule arithmetic in place.
  import { RulePopover } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Rule popover</h1>
  <p class="text-sm text-muted-foreground">The rule arithmetic behind one governed number.</p>
  <div class="grid gap-4">
    <p class="flex items-center gap-2 text-sm">
      <span class="font-medium">Meals total $184.00</span>
      <RulePopover
        title="Per-diem meals rule"
        body="$42.50 for each of 4 weekdays plus the $14.00 weekend supplement."
      />
    </p>
    <div class="grid gap-2">
      <p class="flex items-center gap-2 text-lg font-medium">
        <span>November policy spend</span>
        <RulePopover
          title="Policy spend rule"
          body="Approved expenses plus the per-diem accrual for open trips."
          side="bottom"
        />
      </p>
      <p class="text-sm text-muted-foreground tabular-nums">$12,480.00 across 96 expenses.</p>
    </div>
  </div>
</div>
