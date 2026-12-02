// The page types of the LiteSpec shared UI package: one component per page
// type in schemas/page-types.yaml, with props from src/page-types.generated.ts.
export { default as ListPage } from "./list-page.svelte";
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
