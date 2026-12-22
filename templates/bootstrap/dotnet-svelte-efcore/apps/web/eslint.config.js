// The lint setup of the __PROJECT__ web app: the shared LiteSpec rules for
// Svelte frontends (no raw colors outside app.css, typed route imports,
// generated query keys, thin routes) spread over the whole app.
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
