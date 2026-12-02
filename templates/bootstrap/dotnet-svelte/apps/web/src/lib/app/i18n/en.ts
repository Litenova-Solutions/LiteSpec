// The English sentences of the __PROJECT__ web app: the labels each route
// passes to its page type, keyed by screen and region. Generated routes read
// their title, columns, empty and failure sentences from here under
// screens.<screen-name>.<region>.<field>; the records hold the same facts
// for the model, and this file carries the product copy.
export const words = {
  shell: {
    appName: "__PROJECT__",
    skipLink: "Skip to content",
    navigationLabel: "Primary",
    menuLabel: "Menu",
    signIn: "Development sign-in",
  },
  screens: {
    "check-in-list": {
      title: "Check-ins",
      columns: {
        recordedAt: "Recorded",
        note: "Note",
        state: "State",
      },
      empty: "No check-ins are recorded yet.",
      failed: "The check-ins could not be loaded. Try again in a moment.",
    },
    "check-in-record": {
      title: "Check-in",
      missing: "This check-in does not exist.",
      failed: "The check-in could not be loaded. Try again in a moment.",
      sections: {
        title: "Details",
        recordedAt: "Recorded",
        note: "Note",
        state: "State",
      },
    },
    home: {
      title: "Health check-ins",
      description: "The __PROJECT__ sample tracks health check-ins through three screens.",
      workLists: {
        "recent-check-ins": {
          title: "Recent check-ins",
          columns: {
            recordedAt: "Recorded",
            state: "State",
          },
          empty: "No check-ins are recorded yet.",
          failed: "The check-ins could not be loaded. Try again in a moment.",
        },
      },
    },
  },
} as const;
