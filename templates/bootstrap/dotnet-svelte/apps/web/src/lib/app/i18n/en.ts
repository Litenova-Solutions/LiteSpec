// The English sentences of the __PROJECT__ web app: the labels each page
// template takes, keyed by screen and by the template's own label names. The
// records hold the same facts for the model, and this file carries the product
// copy. Every key here has the same key in nl.ts; the dictionary check fails when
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
    checkInStates: {
      recorded: "Recorded",
    },
  },
  screens: {
    "check-in-list": {
      title: "Check-ins",
      description: "Recorded check-ins, newest first.",
      columns: {
        checkInId: "Check-in",
        recordedAt: "Recorded",
        note: "Note",
        state: "State",
      },
      filters: {},
      choices: {},
      all: "All",
      result: "result",
      results: "results",
      zone: "Times in",
      states: {
        "first-use": {
          title: "No check-ins yet",
          description: "No check-ins are recorded yet.",
        },
        error: {
          title: "Check-ins unavailable",
          description: "The check-ins could not be loaded. Try again in a moment.",
        },
        forbidden: {
          title: "Sign in required",
          description: "Sign in to read check-ins.",
        },
      },
    },
    "check-in-record": {
      title: "Check-in",
      factsLabel: "Details",
      activityLabel: "Activity",
      listLabel: "Check-ins",
      back: "Back to check-ins",
      openFullPage: "Open full page",
      backToList: "Back to list",
      emptyDetail: "Select a check-in to see its details.",
      titleFact: "checkInId",
      statusFact: "state",
      facts: {
        recordedAt: "Recorded",
        note: "Note",
      },
      states: {
        "not-found": {
          title: "Check-in not found",
          description: "This check-in does not exist.",
        },
        error: {
          title: "Check-in unavailable",
          description: "The check-in could not be loaded. Try again in a moment.",
        },
        forbidden: {
          title: "Sign in required",
          description: "Sign in to read this check-in.",
        },
      },
    },
    home: {
      title: "Health check-ins",
      description: "The __PROJECT__ sample tracks health check-ins through three screens.",
      openCheckIns: "Open check-ins",
      attention: "Attention",
      queues: "Queues",
    },
  },
} as const;
