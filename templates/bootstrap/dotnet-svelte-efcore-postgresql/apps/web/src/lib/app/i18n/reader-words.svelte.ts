// The reader words of the web app: the whole dictionary in the language
// the reader reads. A route calls readerWords once during its
// initialization and derives its screen from current, so a language change
// updates the route. The language comes from the document language the root
// layout sets; English and Dutch carry the same keys.
import { words as englishWords } from "./en.ts";
import { words as dutchWords } from "./nl.ts";

type WidenStrings<T> = T extends string ? string : { readonly [K in keyof T]: WidenStrings<T[K]> };

export type ReaderWords = WidenStrings<typeof englishWords>;

const dictionaries = { en: englishWords, nl: dutchWords } satisfies Record<string, ReaderWords>;

type Locale = keyof typeof dictionaries;

function localeOf(tag: string): Locale {
  return tag.toLowerCase().startsWith("nl") ? "nl" : "en";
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
