// The change call of the Claimwick settings page: posts whether the manager
// gets approval reminders, with the reason when the manager skips them. The
// manager comes from the session the route reads, and the server checks that
// the signed-in caller is that manager or finance.
import { changeReminderPreference } from "@claimwick/api";

export type ChangeReminderPreferenceInput = {
  manager: string;
  receivesReminders: boolean;
  reason: string | null;
};

export async function changeReminderPreferenceCommand(input: ChangeReminderPreferenceInput): Promise<void> {
  await changeReminderPreference({
    throwOnError: true,
    path: { managerId: input.manager },
    query: { receivesReminders: input.receivesReminders, reason: input.reason ?? undefined },
  });
}
