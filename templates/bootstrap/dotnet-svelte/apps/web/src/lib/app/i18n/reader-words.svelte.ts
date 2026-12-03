// The reader words of the web app: the whole dictionary in the language
// the reader reads. A route calls readerWords once during its
// initialization and derives its screen from current, so a language change
// updates the route. The language comes from the document language the root
// layout sets; the single English dictionary answers every tag until the app
// ships a second locale beside it.
import { words as englishWords } from "./en.ts";

export type ReaderWords = typeof englishWords;

const dictionaries = { en: englishWords };

type Locale = keyof typeof dictionaries;

function localeOf(_tag: string): Locale {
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
