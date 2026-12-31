import i18n from 'i18next';
import XHR from 'i18next-http-backend';
import { initReactI18next } from 'react-i18next';
import * as locales from './locales';

const options = {
  order: ['querystring', 'navigator'],
  lookupQuerystring: 'lng',
};

type Translation = { [key: string]: string };

type Translations = {
  [key: string]: { translation: Translation };
};

// each by its own name, to be found by who does not read the current one
export const languages = [
  {code: 'en', name: 'English'},
  {code: 'de', name: 'Deutsch'},
  {code: 'es', name: 'Español'},
  {code: 'fr', name: 'Français'},
  {code: 'it', name: 'Italiano'},
  {code: 'pt', name: 'Português'},
  {code: 'ru', name: 'Русский'},
];

const typedTranslations: Translations = locales;

const resources: Translations = Object.keys(typedTranslations).reduce((acc, key) => {
  acc[key] = typedTranslations[key];
  return acc;
}, {} as Translations);

// until the settings say which one the user chose: the one of the system
const systemLanguage = (navigator.language ?? '').split('-')[0].toLowerCase();

i18n
  .use(XHR)
  .use(initReactI18next)
  .init({
    debug: false,
    lng: languages.some((l) => l.code === systemLanguage) ? systemLanguage : 'en',
    fallbackLng: 'en',
    interpolation: {
      escapeValue: false,
    },
    detection: options,
    resources: resources,
  });

// for the screen reader, and for what writes numbers without a component around it
const onPage = (language: string) => {
  document.documentElement.lang = language;
};
onPage(i18n.language);
i18n.on('languageChanged', onPage);

export default i18n;
