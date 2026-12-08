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
    backHome: "Terug naar home",
  },
  screens: {
    "check-in-list": {
      title: "Check-ins",
      description: "Opgenomen check-ins, nieuwste eerst.",
      columns: {
        recordedAt: "Opgenomen",
        note: "Notitie",
        state: "Status",
      },
      emptyTitle: "Nog geen check-ins",
      empty: "Er zijn nog geen check-ins opgenomen.",
      errorTitle: "Check-ins niet beschikbaar",
      failed: "De check-ins konden niet worden geladen. Probeer het zo opnieuw.",
      signedOutTitle: "Aanmelden vereist",
      signedOutDescription: "Meld je aan om check-ins te lezen.",
    },
    "check-in-record": {
      title: "Check-in",
      missingTitle: "Check-in niet gevonden",
      missing: "Deze check-in bestaat niet.",
      errorTitle: "Check-in niet beschikbaar",
      failed: "De check-in kon niet worden geladen. Probeer het zo opnieuw.",
      signedOutTitle: "Aanmelden vereist",
      signedOutDescription: "Meld je aan om deze check-in te lezen.",
      backToList: "Terug naar check-ins",
      sections: {
        title: "Details",
        recordedAt: "Opgenomen",
        note: "Notitie",
        state: "Status",
      },
    },
    home: {
      title: "Gezondheid check-ins",
      description: "Het __PROJECT__-voorbeeld volgt gezondheid check-ins via drie schermen.",
      openCheckIns: "Check-ins openen",
    },
  },
};
