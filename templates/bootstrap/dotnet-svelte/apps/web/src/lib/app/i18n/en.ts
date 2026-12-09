// The English sentences of the __PROJECT__ web app: the labels each route
// passes to PageFrame and DataTable, keyed by screen and region. The records
// hold the same facts for the model, and this file carries the product copy.
// Every key here has the same key in nl.ts; the dictionary check fails when
// a key is missing on either side.
export const words = {
  shell: {
    appName: "__PROJECT__",
    skipLink: "Skip to content",
    navigationLabel: "Primary",
    menuLabel: "Menu",
    signIn: "Development sign-in",
    themeToggle: "Toggle theme",
  },
  common: {
    retry: "Try again",
    backHome: "Back to home",
  },
  screens: {
    "check-in-list": {
      title: "Check-ins",
      description: "Recorded check-ins, newest first.",
      columns: {
        recordedAt: "Recorded",
        note: "Note",
        state: "State",
      },
      emptyTitle: "No check-ins yet",
      empty: "No check-ins are recorded yet.",
      errorTitle: "Check-ins unavailable",
      failed: "The check-ins could not be loaded. Try again in a moment.",
      signedOutTitle: "Sign in required",
      signedOutDescription: "Sign in to read check-ins.",
    },
    "check-in-record": {
      title: "Check-in",
      missingTitle: "Check-in not found",
      missing: "This check-in does not exist.",
      errorTitle: "Check-in unavailable",
      failed: "The check-in could not be loaded. Try again in a moment.",
      signedOutTitle: "Sign in required",
      signedOutDescription: "Sign in to read this check-in.",
      backToList: "Back to check-ins",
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
      openCheckIns: "Open check-ins",
    },
  },
} as const;
