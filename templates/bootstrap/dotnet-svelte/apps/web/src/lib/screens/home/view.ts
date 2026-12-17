// The home view of the __PROJECT__ web app: the commands the home screen
// offers, built from the words and the href the screen contract names.
import type { TemplateCommand } from "#lib/components/blocks/template-helpers.js";

/**
 * The commands of the home screen: one primary command that opens the
 * check-in list.
 * @param openLabel the label of the open-list command.
 * @param listHref the href of the check-in list screen.
 * @returns the home screen commands.
 */
export function homeCommandsOf(openLabel: string, listHref: string): TemplateCommand[] {
  return [
    {
      id: "screen/__SCOPE__-app.check-in-list",
      label: openLabel,
      href: listHref,
      primary: true,
    },
  ];
}
