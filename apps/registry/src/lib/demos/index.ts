import type { Component } from 'svelte';
import AppShellDemo from './AppShellDemo.svelte';
import AttentionChipsDemo from './AttentionChipsDemo.svelte';
import BreakdownListDemo from './BreakdownListDemo.svelte';
import ChartCardDemo from './ChartCardDemo.svelte';
import ComboboxDemo from './ComboboxDemo.svelte';
import CompanionSheetDemo from './CompanionSheetDemo.svelte';
import ConfirmDialogDemo from './ConfirmDialogDemo.svelte';
import DataTableDemo from './DataTableDemo.svelte';
import DatePickerDemo from './DatePickerDemo.svelte';
import FilterBarDemo from './FilterBarDemo.svelte';
import MetricStripDemo from './MetricStripDemo.svelte';
import PageFrameDemo from './PageFrameDemo.svelte';
import QueueListDemo from './QueueListDemo.svelte';
import ReadinessChecklistDemo from './ReadinessChecklistDemo.svelte';
import ShellAuthDemo from './ShellAuthDemo.svelte';
import ShellTopbarDemo from './ShellTopbarDemo.svelte';
import StatusBadgeDemo from './StatusBadgeDemo.svelte';
import TableHelpersDemo from './TableHelpersDemo.svelte';
import TableToolbarDemo from './TableToolbarDemo.svelte';
import WizardStepperDemo from './WizardStepperDemo.svelte';
import type { DemoProps } from './types.js';

export type { DemoProps };

export const demoBySlug: Record<string, Component<DemoProps>> = {
	'litespec-shell-sidebar': AppShellDemo,
	'litespec-shell-topbar': ShellTopbarDemo,
	'litespec-shell-auth': ShellAuthDemo,
	'litespec-page-frame': PageFrameDemo,
	'litespec-data-table': DataTableDemo,
	'litespec-filter-bar': FilterBarDemo,
	'litespec-confirm-dialog': ConfirmDialogDemo,
	'litespec-status-badge': StatusBadgeDemo,
	'litespec-combobox': ComboboxDemo,
	'litespec-date-picker': DatePickerDemo,
	'litespec-chart-card': ChartCardDemo,
	'litespec-table-helpers': TableHelpersDemo,
	'litespec-table-toolbar': TableToolbarDemo,
	'litespec-metric-strip': MetricStripDemo,
	'litespec-wizard-stepper': WizardStepperDemo,
	'litespec-readiness-checklist': ReadinessChecklistDemo,
	'litespec-attention-chips': AttentionChipsDemo,
	'litespec-breakdown-list': BreakdownListDemo,
	'litespec-queue-list': QueueListDemo,
	'litespec-companion-sheet': CompanionSheetDemo
};
