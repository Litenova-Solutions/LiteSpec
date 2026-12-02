// The lint setup of the __PROJECT__ web app: layout comes from
// @litespec/ui-svelte, never from utilities, arbitrary values or inline
// styles, so the app carries no page rules of its own and spreads the
// shared recommended config.
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
