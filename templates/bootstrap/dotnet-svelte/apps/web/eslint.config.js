// The lint setup of the __PROJECT__ web app: the shared LiteSpec rules for
// Svelte routes (no raw colors outside app.css, typed route imports, const
// assertions on generated contract ids) spread over the whole app.
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
