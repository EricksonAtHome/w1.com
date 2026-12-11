import { derived } from 'svelte/store';
import { page } from '$app/stores';
import { localizeHref, parseLanguage, type Language } from './language';

/**
 * Fixed texts of the website itself (buttons, labels, messages). Everything else, such as page texts,
 * menus and the footer, comes from the CMS in the visitor's language.
 */
const en = {
  skipToContent: 'Skip to content',
  mainMenu: 'Main',
  footerMenu: 'Footer',
  language: 'Language',
  search: 'Search',
  logIn: 'Log in',
  signOut: 'Sign out',
  home: 'home',
  searchSite: 'Search DIRACO',
  searchPrompt: 'What are you looking for?',
  searchWhere: 'Where to search',
  searchEverywhere: 'All of DIRACO',
  ourActivities: 'Our activities',
  news: 'News',
  searchTitle: 'Search',
  searchIntro: 'Find pages, investment activities and news on this website.',
  oneResult: '1 result',
  results: '{count} results',
  resultsFor: 'for “{query}”',
  resultsIn: 'in {area}',
  noResults: 'Nothing matched your search. Try other or fewer words.',
  visit: 'Visit',
  readMore: 'Read more',
  visitWebsite: 'Visit website',
  learnMore: 'Learn more',
  learnMoreAbout: 'Learn more about {name}',
  overview: 'Overview',
  keyInformation: 'Key information',
  otherActivities: 'Other activities',
  allActivities: 'All activities',
  backToGroup: 'Back to Our Group',
  backToNews: 'Back to News',
  company: 'Company',
  address: 'Address',
  email: 'Email',
  phone: 'Phone',
  notFound: 'Page not found',
  notFoundText: 'The page you are looking for does not exist or has moved.',
  somethingWrong: 'Something went wrong',
  goHome: 'Go to the homepage',
  signIn: 'Sign-in',
  tryAgain: 'Try again'
};

export type MessageKey = keyof typeof en;

const ar: Record<MessageKey, string> = {
  skipToContent: 'انتقل إلى المحتوى',
  mainMenu: 'القائمة الرئيسية',
  footerMenu: 'روابط التذييل',
  language: 'اللغة',
  search: 'بحث',
  logIn: 'تسجيل الدخول',
  signOut: 'تسجيل الخروج',
  home: 'الصفحة الرئيسية',
  searchSite: 'ابحث في درعكو',
  searchPrompt: 'عمّ تبحث؟',
  searchWhere: 'مكان البحث',
  searchEverywhere: 'كل درعكو',
  ourActivities: 'أنشطتنا',
  news: 'الأخبار',
  searchTitle: 'بحث',
  searchIntro: 'ابحث عن الصفحات والأنشطة الاستثمارية والأخبار في هذا الموقع.',
  oneResult: 'نتيجة واحدة',
  results: '{count} نتائج',
  resultsFor: 'عن «{query}»',
  resultsIn: 'في {area}',
  noResults: 'لا توجد نتائج مطابقة لبحثك. جرّب كلمات أخرى أو أقل.',
  visit: 'زيارة',
  readMore: 'اقرأ المزيد',
  visitWebsite: 'زيارة الموقع',
  learnMore: 'اعرف المزيد',
  learnMoreAbout: 'اعرف المزيد عن {name}',
  overview: 'نظرة عامة',
  keyInformation: 'معلومات أساسية',
  otherActivities: 'أنشطة أخرى',
  allActivities: 'جميع الأنشطة',
  backToGroup: 'العودة إلى مجموعتنا',
  backToNews: 'العودة إلى الأخبار',
  company: 'الشركة',
  address: 'العنوان',
  email: 'البريد الإلكتروني',
  phone: 'الهاتف',
  notFound: 'الصفحة غير موجودة',
  notFoundText: 'الصفحة التي تبحث عنها غير موجودة أو تم نقلها.',
  somethingWrong: 'حدث خطأ ما',
  goHome: 'الذهاب إلى الصفحة الرئيسية',
  signIn: 'تسجيل الدخول',
  tryAgain: 'حاول مرة أخرى'
};

export const messages: Record<Language, Record<MessageKey, string>> = { en, ar };

/** A fixed text in the given language, with {name} placeholders filled in. */
export function translate(lang: Language, key: MessageKey, values: Record<string, string | number> = {}): string {
  return messages[lang][key].replace(/\{(\w+)\}/g, (_, name: string) => String(values[name] ?? ''));
}

/** "1 result", "3 results" — Arabic has its own forms for one, two, a few and many. */
export function resultCount(lang: Language, count: number): string {
  if (lang === 'ar') {
    if (count === 1) return 'نتيجة واحدة';
    if (count === 2) return 'نتيجتان';
    if (count >= 3 && count <= 10) return `${count} نتائج`;
    return `${count} نتيجة`;
  }
  return count === 1 ? translate(lang, 'oneResult') : translate(lang, 'results', { count });
}

/** The visitor's language, from the layout data. */
export const lang = derived(page, ($page) => parseLanguage($page.data.lang as string | undefined));

/** `$t('search')` in a component gives the text in the visitor's language. */
export const t = derived(lang, ($lang) => (key: MessageKey, values?: Record<string, string | number>) => translate($lang, key, values));

/** `$link('/about')` gives the address of a page of this site in the visitor's language (/ar/about in Arabic). */
export const link = derived(lang, ($lang) => <T extends string | null | undefined>(href: T): T => localizeHref(href, $lang));
