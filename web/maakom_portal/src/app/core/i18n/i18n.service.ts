import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { BRAND } from '../brand/brand';

export type Lang = 'en' | 'ar';
export interface Dictionary {
  [key: string]: string | Dictionary;
}
export type FlatDictionary = Record<string, string>;
export type DictionaryLoader = (lang: Lang) => Promise<Dictionary>;

export const LANG_STORAGE_KEY = 'maakom.portal.lang';

/** Flattens `{ a: { b: 'x' } }` into `{ 'a.b': 'x' }`. */
export function flattenDictionary(dict: Dictionary, prefix = '', out: FlatDictionary = {}): FlatDictionary {
  for (const [key, value] of Object.entries(dict)) {
    const path = prefix ? `${prefix}.${key}` : key;
    if (typeof value === 'string') out[path] = value;
    else flattenDictionary(value, path, out);
  }
  return out;
}

/** Replaces `{name}` placeholders. Unknown placeholders are left untouched. */
export function interpolate(template: string, params?: Record<string, unknown>): string {
  if (!params) return template;
  return template.replace(/\{(\w+)\}/g, (match, name: string) =>
    params[name] === undefined || params[name] === null ? match : String(params[name])
  );
}

/** "InProgress" → "In progress", "SLA_BREACH" → "Sla breach". Used as a last-resort label. */
export function humanize(value: string): string {
  const spaced = value
    .replace(/[_-]+/g, ' ')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
    .trim()
    .toLowerCase();
  return spaced.charAt(0).toUpperCase() + spaced.slice(1);
}

const defaultLoader: DictionaryLoader = (lang) =>
  lang === 'ar'
    ? import('../../../i18n/ar.json').then((m) => m.default as Dictionary)
    : import('../../../i18n/en.json').then((m) => m.default as Dictionary);

/**
 * Lightweight runtime-switchable i18n: JSON dictionaries (lazy chunks), persisted choice, `dir`/`lang` on <html>,
 * bilingual field picking and Intl-based formatting. Default language is English.
 */
@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly document = inject(DOCUMENT);
  private readonly brand = inject(BRAND);
  private readonly dictionaries = signal<Partial<Record<Lang, FlatDictionary>>>({});
  private loader: DictionaryLoader = defaultLoader;

  readonly lang = signal<Lang>('en');
  readonly dir = computed(() => (this.lang() === 'ar' ? 'rtl' : 'ltr'));
  readonly isRtl = computed(() => this.lang() === 'ar');
  /** Locale for Intl formatting: Gregorian calendar with Latin digits in Arabic for operational clarity. */
  readonly locale = computed(() => (this.lang() === 'ar' ? 'ar-SA-u-ca-gregory-nu-latn' : 'en-GB'));

  /** Test hook / alternative source of dictionaries. */
  useLoader(loader: DictionaryLoader): void {
    this.loader = loader;
  }

  async init(): Promise<void> {
    const stored = this.readStoredLang();
    await this.ensureLoaded('en');
    await this.setLanguage(stored ?? 'en');
  }

  async setLanguage(lang: Lang): Promise<void> {
    await this.ensureLoaded(lang);
    this.lang.set(lang);
    try {
      localStorage.setItem(LANG_STORAGE_KEY, lang);
    } catch {
      /* storage unavailable (private mode) */
    }
    const html = this.document.documentElement;
    html.lang = lang;
    html.dir = lang === 'ar' ? 'rtl' : 'ltr';
  }

  toggle(): Promise<void> {
    return this.setLanguage(this.lang() === 'ar' ? 'en' : 'ar');
  }

  /**
   * Translates a key; falls back to English, then to the key itself. Reads signals (reactive in templates).
   * `{brand}` resolves to the active brand's name in the current language unless a `brand` param is passed.
   */
  t(key: string, params?: Record<string, unknown>): string {
    const dicts = this.dictionaries();
    const value = dicts[this.lang()]?.[key] ?? dicts.en?.[key];
    if (value === undefined) return key;
    const brand = this.lang() === 'ar' ? this.brand.nameAr : this.brand.nameEn;
    return interpolate(value, { brand, ...params });
  }

  has(key: string): boolean {
    const dicts = this.dictionaries();
    return dicts[this.lang()]?.[key] !== undefined || dicts.en?.[key] !== undefined;
  }

  /** Label for a server enum value (`enum.<Enum>.<Value>`), humanized when missing. */
  enumLabel(enumName: string, value: string | null | undefined): string {
    if (value === null || value === undefined || value === '') return '—';
    const key = `enum.${enumName}.${value}`;
    return this.has(key) ? this.t(key) : humanize(value);
  }

  /** Picks the Arabic or English variant of a bilingual value according to the current language. */
  pick(en: string | null | undefined, ar: string | null | undefined): string {
    const preferred = this.lang() === 'ar' ? ar : en;
    return (preferred && preferred.trim()) || en || ar || '';
  }

  /** `bi(hospital, 'name')` reads `nameEn` / `nameAr`. */
  bi(source: object | null | undefined, field: string): string {
    if (!source) return '';
    const record = source as Record<string, unknown>;
    return this.pick(record[`${field}En`] as string | null | undefined, record[`${field}Ar`] as string | null | undefined);
  }

  formatDate(value: string | Date | null | undefined, preset: DatePreset = 'medium', timeZone?: string | null): string {
    if (!value) return '—';
    const date = typeof value === 'string' ? new Date(value) : value;
    if (Number.isNaN(date.getTime())) return '—';
    const options: Intl.DateTimeFormatOptions = { ...DATE_PRESETS[preset] };
    if (timeZone) options.timeZone = timeZone;
    try {
      return new Intl.DateTimeFormat(this.locale(), options).format(date);
    } catch {
      return new Intl.DateTimeFormat(this.locale(), DATE_PRESETS[preset]).format(date);
    }
  }

  formatRelative(value: string | Date | null | undefined, now: number = Date.now()): string {
    if (!value) return '—';
    const date = typeof value === 'string' ? new Date(value) : value;
    const diffSeconds = Math.round((date.getTime() - now) / 1000);
    const abs = Math.abs(diffSeconds);
    const rtf = new Intl.RelativeTimeFormat(this.locale(), { numeric: 'auto' });
    if (abs < 45) return rtf.format(diffSeconds, 'second');
    if (abs < 45 * 60) return rtf.format(Math.round(diffSeconds / 60), 'minute');
    if (abs < 22 * 3600) return rtf.format(Math.round(diffSeconds / 3600), 'hour');
    if (abs < 26 * 86400) return rtf.format(Math.round(diffSeconds / 86400), 'day');
    return this.formatDate(date, 'date');
  }

  formatNumber(value: number | null | undefined, maxFractionDigits = 0): string {
    if (value === null || value === undefined || Number.isNaN(value)) return '—';
    return new Intl.NumberFormat(this.locale(), { maximumFractionDigits: maxFractionDigits }).format(value);
  }

  /** Formats an amount in ITS OWN currency (never converts). */
  formatMoney(amount: number | null | undefined, currency: string | null | undefined): string {
    if (amount === null || amount === undefined) return '—';
    if (!currency) return this.formatNumber(amount, 2);
    try {
      return new Intl.NumberFormat(this.locale(), { style: 'currency', currency, maximumFractionDigits: 2 }).format(amount);
    } catch {
      return `${this.formatNumber(amount, 2)} ${currency}`;
    }
  }

  /** Compact duration such as "2h 05m", "4m 10s", "1d 3h". */
  formatDuration(totalSeconds: number | null | undefined): string {
    if (totalSeconds === null || totalSeconds === undefined || Number.isNaN(totalSeconds)) return '—';
    const s = Math.max(0, Math.round(totalSeconds));
    const d = Math.floor(s / 86400);
    const h = Math.floor((s % 86400) / 3600);
    const m = Math.floor((s % 3600) / 60);
    const sec = s % 60;
    const u = (k: string) => this.t(`units.${k}`);
    if (d > 0) return `${d}${u('d')} ${h}${u('h')}`;
    if (h > 0) return `${h}${u('h')} ${String(m).padStart(2, '0')}${u('m')}`;
    if (m > 0) return `${m}${u('m')} ${String(sec).padStart(2, '0')}${u('s')}`;
    return `${sec}${u('s')}`;
  }

  private async ensureLoaded(lang: Lang): Promise<void> {
    if (this.dictionaries()[lang]) return;
    const dict = flattenDictionary(await this.loader(lang));
    this.dictionaries.update((current) => ({ ...current, [lang]: dict }));
  }

  private readStoredLang(): Lang | null {
    try {
      const value = localStorage.getItem(LANG_STORAGE_KEY);
      return value === 'ar' || value === 'en' ? value : null;
    } catch {
      return null;
    }
  }
}

export type DatePreset = 'short' | 'medium' | 'long' | 'date' | 'time' | 'timeSeconds' | 'dayMonth';

const DATE_PRESETS: Record<DatePreset, Intl.DateTimeFormatOptions> = {
  short: { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' },
  medium: { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' },
  long: { weekday: 'short', day: '2-digit', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZoneName: 'short' },
  date: { day: '2-digit', month: 'short', year: 'numeric' },
  time: { hour: '2-digit', minute: '2-digit' },
  timeSeconds: { hour: '2-digit', minute: '2-digit', second: '2-digit' },
  dayMonth: { day: '2-digit', month: 'short' }
};
