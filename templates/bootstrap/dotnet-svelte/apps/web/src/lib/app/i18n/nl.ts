// The Dutch sentences of the __PROJECT__ web app: the same keys as en.ts,
// so the dictionary check passes with full en/nl parity. The records hold
// the same facts for the model, and this file carries the product copy.
import type { ReaderWords } from "./reader-words.svelte.ts";

export const words: ReaderWords = {
  shell: {
    appName: "__PROJECT__",
    skipLink: "Direct naar inhoud",
    navigationLabel: "Primair",
    menuLabel: "Menu",
    signIn: "Ontwikkel-aanmelding",
    themeToggle: "Thema wisselen",
  },
  common: {
    retry: "Probeer opnieuw",
    checkInStates: {
      recorded: "Vastgelegd",
    },
  },
  screens: {
    "check-in-list": {
      title: "Check-ins",
      description: "Vastgelegde check-ins, nieuwste eerst.",
      columns: {
        checkInId: "Check-in",
        recordedAt: "Opgenomen",
        note: "Notitie",
        state: "Status",
      },
      filters: {},
      choices: {},
      all: "Alle",
      result: "resultaat",
      results: "resultaten",
      zone: "Tijden in",
      states: {
        "first-use": {
          title: "Nog geen check-ins",
          description: "Er zijn nog geen check-ins vastgelegd.",
        },
        error: {
          title: "Check-ins niet beschikbaar",
          description: "De check-ins konden niet worden geladen. Probeer het zo opnieuw.",
        },
        forbidden: {
          title: "Aanmelden vereist",
          description: "Meld je aan om check-ins te lezen.",
        },
      },
    },
    "check-in-record": {
      title: "Check-in",
      factsLabel: "Details",
      activityLabel: "Activiteit",
      listLabel: "Check-ins",
      back: "Terug naar check-ins",
      openFullPage: "Volledige pagina openen",
      backToList: "Terug naar de lijst",
      emptyDetail: "Kies een check-in om de details te zien.",
      titleFact: "checkInId",
      statusFact: "state",
      facts: {
        recordedAt: "Opgenomen",
        note: "Notitie",
      },
      states: {
        "not-found": {
          title: "Check-in niet gevonden",
          description: "Deze check-in bestaat niet.",
        },
        error: {
          title: "Check-in niet beschikbaar",
          description: "De check-in kon niet worden geladen. Probeer het zo opnieuw.",
        },
        forbidden: {
          title: "Aanmelden vereist",
          description: "Meld je aan om deze check-in te lezen.",
        },
      },
    },
    home: {
      title: "Gezondheid check-ins",
      description: "Het __PROJECT__-voorbeeld volgt gezondheid check-ins via drie schermen.",
      openCheckIns: "Check-ins openen",
      attention: "Aandacht",
      queues: "Wachtrijen",
    },
  },
};
