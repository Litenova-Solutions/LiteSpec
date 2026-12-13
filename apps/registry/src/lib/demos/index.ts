import type { Component } from 'svelte';
import type { DemoProps } from './types.js';

export type { DemoProps };

export type DemoComponent = Component<DemoProps>;

export type DemoLoader = () => Promise<{ default: DemoComponent }>;

/**
 * One lazy loader per showcase slug. The preview page imports only the
 * loader for the slug it renders, so a catalog frame never downloads the
 * other demos. Keep this map in step with `registry/registry.json`: the
 * catalog page and the stress suite iterate that manifest, and a slug in
 * the manifest without a loader here shows the preview error state.
 */
export const demoLoaders: Record<string, DemoLoader> = {
	'litespec-shell-sidebar': () => import('./AppShellDemo.svelte'),
	'litespec-shell-topbar': () => import('./ShellTopbarDemo.svelte'),
	'litespec-auth-page': () => import('./AuthPageDemo.svelte'),
	'litespec-page-frame': () => import('./PageFrameDemo.svelte'),
	'litespec-stack': () => import('./StackDemo.svelte'),
	'litespec-cluster': () => import('./ClusterDemo.svelte'),
	'litespec-grid': () => import('./GridDemo.svelte'),
	'litespec-split': () => import('./SplitDemo.svelte'),
	'litespec-section': () => import('./SectionDemo.svelte'),
	'litespec-data-table': () => import('./DataTableDemo.svelte'),
	'litespec-confirm-dialog': () => import('./ConfirmDialogDemo.svelte'),
	'litespec-status-badge': () => import('./StatusBadgeDemo.svelte'),
	'litespec-combobox': () => import('./ComboboxDemo.svelte'),
	'litespec-chart-card': () => import('./ChartCardDemo.svelte'),
	'litespec-table-helpers': () => import('./TableHelpersDemo.svelte'),
	'litespec-shell-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-overlay-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-combobox-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-chart-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-table-toolbar-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-workflow-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-fact-list-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-date-input-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-layout-list-detail-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-layout-flow-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-layout-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-value-format': () => import('./HelperModuleDemo.svelte'),
	'litespec-template-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-home-page-helpers': () => import('./HelperModuleDemo.svelte'),
	'litespec-table-toolbar': () => import('./TableToolbarDemo.svelte'),
	'litespec-metric-strip': () => import('./MetricStripDemo.svelte'),
	'litespec-wizard-stepper': () => import('./WizardStepperDemo.svelte'),
	'litespec-readiness-checklist': () => import('./ReadinessChecklistDemo.svelte'),
	'litespec-attention-chips': () => import('./AttentionChipsDemo.svelte'),
	'litespec-breakdown-list': () => import('./BreakdownListDemo.svelte'),
	'litespec-queue-list': () => import('./QueueListDemo.svelte'),
	'litespec-companion-sheet': () => import('./CompanionSheetDemo.svelte'),
	'litespec-date-range-picker': () => import('./DateRangePickerDemo.svelte'),
	'litespec-date-input': () => import('./DateInputDemo.svelte'),
	'litespec-multi-select-combobox': () => import('./MultiSelectComboboxDemo.svelte'),
	'litespec-command-palette': () => import('./CommandPaletteDemo.svelte'),
	'litespec-action-banner-strip': () => import('./ActionBannerStripDemo.svelte'),
	'litespec-empty-state': () => import('./EmptyStateDemo.svelte'),
	'litespec-underline-tabs': () => import('./UnderlineTabsDemo.svelte'),
	'litespec-detail-drawer': () => import('./DetailDrawerDemo.svelte'),
	'litespec-list-page': () => import('./ListPageDemo.svelte'),
	'litespec-report-page': () => import('./ReportPageDemo.svelte'),
	'litespec-form-page': () => import('./FormPageDemo.svelte'),
	'litespec-form-fields': () => import('./FormFieldsDemo.svelte'),
	'litespec-unsaved-changes-guard': () => import('./UnsavedChangesGuardDemo.svelte'),
	'litespec-error-summary': () => import('./ErrorSummaryDemo.svelte'),
	'litespec-home-page': () => import('./HomePageDemo.svelte'),
	'litespec-wizard-page': () => import('./WizardPageDemo.svelte'),
	'litespec-fact-list': () => import('./FactListDemo.svelte'),
	'litespec-detail-page': () => import('./DetailPageDemo.svelte'),
	'litespec-workbench-page': () => import('./WorkbenchPageDemo.svelte'),
	'litespec-outcome-page': () => import('./OutcomePageDemo.svelte'),
	'litespec-landing-page': () => import('./LandingPageDemo.svelte'),
	'litespec-settings-page': () => import('./SettingsPageDemo.svelte')
};

export function hasDemo(slug: string): boolean {
	return slug in demoLoaders;
}

export async function loadDemo(slug: string): Promise<DemoComponent | undefined> {
	const loader = demoLoaders[slug];
	if (loader === undefined) return undefined;
	const module = await loader();
	return module.default;
}
