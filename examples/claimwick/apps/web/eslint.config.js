// The lint setup of the Claimwick web app: the shared LiteSpec rules for
// Svelte routes (no raw colors outside app.css and typed route imports)
// spread over the whole app.
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
