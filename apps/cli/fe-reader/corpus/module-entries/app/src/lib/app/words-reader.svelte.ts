import { screens as screensEn } from './i18n/en/screens/index.ts';
import { screens as screensNl } from './i18n/nl/screens/index.ts';

export function readerWords(): unknown {
  return { en: screensEn, nl: screensNl };
}
