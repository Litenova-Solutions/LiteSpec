// The reader words of the Claimwick web frontend: the whole dictionary in
// the language the reader reads. A route calls readerWords once during its
// initialization and derives its screen from current, so a language change
// updates the route. The language comes from the document language the root
// layout sets; Dutch reads the Dutch dictionary and every other tag reads
// the English dictionary, which carries the shape every language shares.
import { words as dutchWords } from "./nl.ts";
import { words as englishWords } from "./en.ts";

export type ReaderWords = typeof englishWords;

type Locale = "en" | "nl";

// The Dutch dictionary is checked against the English shape here, so a missing
// Dutch word fails the type check instead of reading as undefined.
const dictionaries: Record<Locale, ReaderWords> = { en: englishWords, nl: dutchWords };

function localeOf(tag: string): Locale {
  const lower = tag.trim().toLowerCase();

  if (lower === "nl" || lower.startsWith("nl-") || lower.startsWith("nl_")) {
    return "nl";
  }

  return "en";
}

export function readerWords(): { readonly current: ReaderWords } {
  let language = $state(typeof document === "undefined" ? "" : document.documentElement.lang);

  $effect(() => {
    const element = document.documentElement;
    const observer = new MutationObserver(() => {
      language = element.lang;
    });
    observer.observe(element, { attributes: true, attributeFilter: ["lang"] });

    return () => observer.disconnect();
  });

  return {
    get current(): ReaderWords {
      return dictionaries[localeOf(language)];
    },
  };
}
