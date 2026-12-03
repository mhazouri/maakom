import { InjectionToken } from '@angular/core';

/**
 * Visual brands of the portal. The deployment selects one (`MAAKOM_BRAND` → API `GET /api/app/branding`); the portal
 * reads it before bootstrap, sets `<html data-brand>` (CSS tokens in styles/_variables.scss) and exposes the definition
 * through the `BRAND` token. See docs/product/BRANDING.md.
 */
export type BrandId = 'maakum' | 'classic';

export const BRAND_IDS: readonly BrandId[] = ['maakum', 'classic'];
export const DEFAULT_BRAND: BrandId = 'maakum';
export const BRAND_STORAGE_KEY = 'maakom.brand';

export interface BrandDefinition {
  id: BrandId;
  nameEn: string;
  nameAr: string;
  /** `<meta name="theme-color">` */
  themeColor: string;
  /** Favicon relative to the portal base href. */
  favicon: string;
  /** Chart palette (validated categorical order: lightness band, chroma, CVD separation, contrast on white). */
  chart: { single: string; hover: string; series: readonly string[]; grid: string; text: string; valueInk: string; tooltip: string };
  /** Map marker tones by case severity, and the name of the "other" tone for the legend. */
  map: { critical: string; high: string; normal: string; resolved: string };
  mapOtherColour: { en: string; ar: string };
}

export const BRANDS: Readonly<Record<BrandId, BrandDefinition>> = {
  maakum: {
    id: 'maakum',
    nameEn: "MA'AKUM",
    nameAr: 'معكم',
    themeColor: '#0E1B3D',
    favicon: 'branding/maakum/favicon.svg',
    chart: {
      single: '#2F6BFF',
      hover: '#0E1B3D',
      series: ['#2F6BFF', '#C76E1A', '#11917A'],
      grid: '#E3E8F2',
      text: '#4F5B78',
      valueInk: '#2A3757',
      tooltip: '#0E1B3D'
    },
    map: { critical: '#FF5A4E', high: '#C48520', normal: '#2F6BFF', resolved: '#7A8399' },
    mapOtherColour: { en: 'blue', ar: 'أزرق' }
  },
  classic: {
    id: 'classic',
    nameEn: "MA'AKOM",
    nameAr: 'معكم',
    themeColor: '#124B3C',
    favicon: 'favicon.svg',
    chart: {
      single: '#17654F',
      hover: '#124B3C',
      series: ['#0E8A62', '#257DE0', '#E0782B'],
      grid: '#E1E8E4',
      text: '#56635E',
      valueInk: '#2F3D38',
      tooltip: '#14211D'
    },
    map: { critical: '#C52F35', high: '#C48520', normal: '#17654F', resolved: '#6B7873' },
    mapOtherColour: { en: 'green', ar: 'أخضر' }
  }
};

export const BRAND = new InjectionToken<BrandDefinition>('BRAND', { providedIn: 'root', factory: () => BRANDS[DEFAULT_BRAND] });

/** Normalises a brand id ("Classic", " maakum ") or returns null when it is not a known brand. */
export function resolveBrandId(raw: unknown): BrandId | null {
  if (typeof raw !== 'string') return null;
  const id = raw.trim().toLowerCase();
  return (BRAND_IDS as readonly string[]).includes(id) ? (id as BrandId) : null;
}

type BrandStorage = Pick<Storage, 'getItem' | 'setItem'>;

function browserStorage(): BrandStorage | null {
  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

/**
 * Asks the API for the deployment's brand. Falls back to the last brand seen (so an unreachable API does not flip the
 * look) and finally to the default brand. Never throws.
 */
export async function loadBrand(
  apiBaseUrl: string,
  fetchFn: typeof fetch = fetch,
  storage: BrandStorage | null = browserStorage(),
  timeoutMs = 4000
): Promise<BrandDefinition> {
  let id: BrandId | null = null;
  const controller = typeof AbortController === 'function' ? new AbortController() : null;
  const timer = controller ? setTimeout(() => controller.abort(), timeoutMs) : null;
  try {
    const response = await fetchFn(`${apiBaseUrl.replace(/\/+$/, '')}/api/app/branding`, {
      cache: 'no-store',
      headers: { Accept: 'application/json' },
      signal: controller?.signal
    });
    if (response.ok) id = resolveBrandId(((await response.json()) as { brand?: unknown })?.brand);
  } catch {
    /* offline / API unavailable: use the cached brand */
  } finally {
    if (timer) clearTimeout(timer);
  }
  if (!id) {
    try {
      id = resolveBrandId(storage?.getItem(BRAND_STORAGE_KEY));
    } catch {
      id = null;
    }
  }
  return BRANDS[id ?? DEFAULT_BRAND];
}

/** Applies the brand to the document (data-brand attribute, favicon, theme colour) and remembers it. */
export function applyBrand(brand: BrandDefinition, doc: Document = document, storage: BrandStorage | null = browserStorage()): void {
  const html = doc.documentElement;
  html.setAttribute('data-brand', brand.id);
  let icon = doc.querySelector<HTMLLinkElement>('link[rel="icon"]');
  if (!icon) {
    icon = doc.createElement('link');
    icon.rel = 'icon';
    doc.head.appendChild(icon);
  }
  icon.type = 'image/svg+xml';
  icon.href = brand.favicon;
  let theme = doc.querySelector<HTMLMetaElement>('meta[name="theme-color"]');
  if (!theme) {
    theme = doc.createElement('meta');
    theme.name = 'theme-color';
    doc.head.appendChild(theme);
  }
  theme.content = brand.themeColor;
  try {
    storage?.setItem(BRAND_STORAGE_KEY, brand.id);
  } catch {
    /* storage unavailable (private mode) */
  }
}
