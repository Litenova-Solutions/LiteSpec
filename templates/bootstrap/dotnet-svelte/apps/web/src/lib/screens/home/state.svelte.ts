// The state of the home screen of the __PROJECT__ web app: the words, the
// contract, and the commands the home route composes. The route stays
// thin and renders the template this state names.
import { screens } from "#lib/app/screen-contracts.generated.ts";
import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
import type { HomePageLabels } from "#lib/components/blocks/HomePage.svelte";
import { homeCommandsOf } from "./view.ts";

/**
 * The home screen state the home route renders.
 * @returns the contract, labels, and commands of the home screen.
 */
export function homeScreen() {
  const words = readerWords();
  const contract = screens["screen/__SCOPE__-app.home"];
  const screen = $derived(words.current.screens.home);
  const listHref = $derived(
    contract.leadsTo["screen/__SCOPE__-app.check-in-list"]?.() ?? "/check-ins",
  );
  const labels = $derived<HomePageLabels>({ ...screen, states: {} });
  const commands = $derived(homeCommandsOf(screen.openCheckIns, listHref));

  return {
    contract,
    get labels() {
      return labels;
    },
    get commands() {
      return commands;
    },
  };
}
