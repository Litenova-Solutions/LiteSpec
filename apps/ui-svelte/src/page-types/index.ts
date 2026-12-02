// The page types of the LiteSpec shared UI package: one component per page
// type in schemas/page-types.yaml, with props from src/page-types.generated.ts.
export { default as HomePage } from "./home-page.svelte";
export { default as ListPage } from "./list-page.svelte";
export { default as RecordPage } from "./record-page.svelte";
export { default as FormPage } from "./form-page.svelte";
export { default as SettingsPage } from "./settings-page.svelte";
export { default as WorkPage } from "./work-page.svelte";
export { default as WizardPage } from "./wizard-page.svelte";
export { default as ReportPage } from "./report-page.svelte";
export { default as AuthPage } from "./auth-page.svelte";
export { default as OutcomePage } from "./outcome-page.svelte";
export { default as LandingPage } from "./landing-page.svelte";
export type {
  AuthPageRegions,
  FormPageRegions,
  HomePageRegions,
  LandingPageRegions,
  ListPageRegions,
  OutcomePageRegions,
  PageTypeName,
  RecordPageRegions,
  ReportPageRegions,
  SettingsPageRegions,
  Width,
  WizardPageRegions,
  WorkPageRegions,
} from "../page-types.generated";
