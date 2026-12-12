// The Dutch dictionary of the Claimwick web frontend.
export const words = {
  shell: {
    appName: "Claimwick",
    skipToContent: "Direct naar hoofdinhoud",
    toggleTheme: "Thema wisselen",
  },
  expenses: {
    listTitle: "Declaraties",
    listCaption: "Uw declaraties, nieuwste eerst",
    loadingList: "Declaraties laden.",
    listFailed: "De declaraties konden niet worden geladen. Probeer het zo opnieuw.",
    newTitle: "Nieuwe declaratie",
    receiptRule: "Voor declaraties boven EUR 25,00 is een bon vereist.",
    submitFailed: "De declaratie kon niet worden ingediend. Probeer het opnieuw.",
    approveFailed: "De declaratie kon niet worden goedgekeurd. Probeer het zo opnieuw.",
    refuseFailed: "De declaratie kon niet worden afgewezen. Probeer het zo opnieuw.",
    attachFailed: "De bon kon niet worden toegevoegd. Probeer het zo opnieuw.",
    reimburseFailed: "De declaratie kon niet worden uitbetaald. Probeer het zo opnieuw.",
    eraseFailed: "De persoonsgegevens konden niet worden gewist. Probeer het zo opnieuw.",
    recordLoading: "Declaratie laden.",
    recordFailed: "De declaratie kon niet worden geladen. Probeer het zo opnieuw.",
    recordMissing: "Deze declaratie bestaat niet.",
  },
  screens: {
    "expense-list": {
      title: "Declaraties",
      primary: "Nieuwe declaratie",
      columns: {
        submittedAt: "Ingediend",
        description: "Omschrijving",
        amount: "Bedrag",
        state: "Status",
        hasReceipt: "Bon",
      },
      cells: {
        receipt: {
          present: "Bon toegevoegd",
          missing: "Geen bon",
        },
      },
      filters: {
        state: {
          label: "Status",
          all: "Alle",
          options: {
            Submitted: "Ingediend",
            Approved: "Goedgekeurd",
            Refused: "Afgewezen",
            Reimbursed: "Uitbetaald",
            Erased: "Gewist",
          },
        },
      },
      empty: "De lijst is leeg. Dien een eerste declaratie in.",
      failed: "De declaraties konden niet worden geladen. Probeer het zo opnieuw.",
    },
    "expense-record": {
      title: "Declaratie",
      missing: "Deze declaratie bestaat niet.",
      failed: "De declaratie kon niet worden geladen. Probeer het zo opnieuw.",
      backToList: "Terug naar declaraties",
      commands: {
        approveExpense: "Goedkeuren",
        refuseExpense: "Afwijzen",
        attachReceipt: "Bon toevoegen",
        reimburseExpense: "Uitbetalen",
      },
      sections: {
        expense: {
          title: "Declaratie",
          expenseId: "Declaratie",
          submittedAt: "Ingediend",
          amount: "Bedrag",
          state: "Status",
        },
      },
    },
    "new-expense": {
      title: "Nieuwe declaratie",
      command: "Declaratie indienen",
      cancelTo: "Terug naar declaraties",
      sections: {
        expense: {
          title: "Declaratie",
          description: "Omschrijving",
          amount: "Bedrag",
          currency: "Valuta",
          receipt: "Bon",
        },
      },
      failed: "De declaratie kon niet worden ingediend. Probeer het opnieuw.",
    },
    "expense-erasure": {
      title: "Persoonsgegevens wissen",
      command: "Persoonsgegevens wissen",
      cancelTo: "Terug naar de declaratie",
      details:
        "Wissen verwijdert de persoonsgegevens van deze declaratie zodra de bewaartermijn eindigt. De declaratiegegevens blijven bewaard voor de controle.",
      dialog: {
        title: "Persoonsgegevens wissen",
        description: "Dit wist de persoonsgegevens nu. Dit kan niet ongedaan worden gemaakt.",
        confirm: "Persoonsgegevens wissen",
        cancel: "Annuleren",
      },
      sections: {
        expense: {
          title: "Declaratie",
          expense: "Declaratie",
        },
      },
      failed: "De persoonsgegevens konden niet worden gewist. Probeer het zo opnieuw.",
    },
    "expense-decision": {
      title: "Beslissing over declaratie",
      failed: "De declaratie kon niet worden geladen. Probeer het zo opnieuw.",
      missing: "Deze declaratie bestaat niet.",
      backToRecord: "Terug naar de declaratie",
      decision: {
        approve: {
          label: "Goedkeuren",
          approveExpense: "Declaratie goedkeuren",
          failed: "De declaratie kon niet worden goedgekeurd. Probeer het zo opnieuw.",
        },
        refuse: {
          label: "Afwijzen",
          refuseExpense: "Declaratie afwijzen",
          reason: "Reden",
          refused: "De declaratie is afgewezen.",
          failed: "De declaratie kon niet worden afgewezen. Probeer het zo opnieuw.",
        },
      },
    },
    home: {
      title: "Start",
      description: "Wat wacht op een beslissing en wat onlangs is uitbetaald.",
      primary: "Nieuwe declaratie",
      links: {
        reports: "Uitbetalingen",
        settings: "Instellingen",
      },
      columns: {
        submittedAt: "Ingediend",
        description: "Omschrijving",
        amount: "Bedrag",
      },
      waiting: {
        title: "Wacht op een beslissing",
        empty: "Geen declaratie wacht op een beslissing.",
      },
      reimbursed: {
        title: "Onlangs uitbetaald",
        empty: "Nog geen declaratie is uitbetaald.",
      },
      failed: "De declaraties konden niet worden geladen. Probeer het zo opnieuw.",
    },
    report: {
      title: "Uitbetalingsoverzicht",
      description: "Elke uitbetaalde declaratie, nieuwste eerst, met de medewerker aan wie zij is betaald.",
      export: "Goedgekeurde declaraties exporteren",
      exporting: "Exporteren",
      columns: {
        reimbursedAt: "Uitbetaald op",
        employee: "Medewerker",
        amount: "Bedrag",
      },
      empty: "Nog geen declaratie is uitbetaald.",
      failed: "Het overzicht kon niet worden geladen. Probeer het zo opnieuw.",
      exportFailed: "De goedgekeurde declaraties konden niet worden geexporteerd. Probeer het zo opnieuw.",
    },
    settings: {
      title: "Instellingen",
      description: "De bondrempel voor het bedrijf en uw herinneringen voor goedkeuring.",
      threshold: {
        title: "Bondrempel",
        description: "Een declaratie boven dit bedrag heeft een bon nodig.",
        amount: "Bedrag",
        currency: "Valuta",
        command: "Drempel opslaan",
        saved: "De bondrempel is opgeslagen.",
      },
      reminders: {
        title: "Herinneringen voor goedkeuring",
        receives: "Stuur mij een herinnering voor een wachtende declaratie",
        reason: "Reden",
        command: "Voorkeur opslaan",
        saved: "Uw herinneringsvoorkeur is opgeslagen.",
        signedOut: "Meld u aan als manager om uw herinneringsvoorkeur te wijzigen.",
      },
      working: "Opslaan",
      failed: "De instelling kon niet worden opgeslagen. Probeer het zo opnieuw.",
    },
    "expense-submitted": {
      title: "Declaratie ingediend",
      heading: "Uw declaratie is ingediend",
      body: "Zij wacht op een beslissing van een manager.",
      viewExpense: "Declaratie bekijken",
      backToList: "Terug naar declaraties",
      missing: "Deze declaratie bestaat niet.",
      failed: "De declaratie kon niet worden geladen. Probeer het zo opnieuw.",
      sections: {
        expense: {
          description: "Omschrijving",
          amount: "Bedrag",
          state: "Status",
        },
      },
    },
  },
};
