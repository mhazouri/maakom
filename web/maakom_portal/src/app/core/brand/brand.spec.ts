import { TestBed } from '@angular/core/testing';
import { BrandMarkComponent } from '../../shared/ui/ui-kit';
import { I18nService } from '../i18n/i18n.service';
import { BRAND, BRANDS, BRAND_STORAGE_KEY, DEFAULT_BRAND, applyBrand, loadBrand, resolveBrandId } from './brand';
import { brandedTitle } from './brand-title.strategy';

function memoryStorage(initial: Record<string, string> = {}) {
  const data = { ...initial };
  return {
    data,
    getItem: (k: string) => (k in data ? data[k]! : null),
    setItem: (k: string, v: string) => {
      data[k] = v;
    }
  };
}

const jsonFetch = (body: unknown, status = 200) =>
  (async () => new Response(JSON.stringify(body), { status })) as unknown as typeof fetch;

describe('brand selection', () => {
  it('defaults to the MA\'AKUM brand', () => {
    expect(DEFAULT_BRAND).toBe('maakum');
    expect(BRANDS.maakum.nameEn).toBe("MA'AKUM");
    expect(BRANDS.classic.nameEn).toBe("MA'AKOM");
  });

  it('normalises known brand ids and rejects others', () => {
    expect(resolveBrandId(' Classic ')).toBe('classic');
    expect(resolveBrandId('MAAKUM')).toBe('maakum');
    expect(resolveBrandId('other')).toBeNull();
    expect(resolveBrandId(42)).toBeNull();
  });

  it('uses the brand published by the API (GET /api/app/branding, never cached)', async () => {
    const calls: { url: string; init?: RequestInit }[] = [];
    const fetchFn = (async (url: string, init?: RequestInit) => {
      calls.push({ url, init });
      return new Response(JSON.stringify({ brand: 'classic' }), { status: 200 });
    }) as unknown as typeof fetch;
    const brand = await loadBrand('http://localhost:8080/', fetchFn, memoryStorage({ [BRAND_STORAGE_KEY]: 'maakum' }));
    expect(brand.id).toBe('classic');
    expect(calls[0]!.url).toBe('http://localhost:8080/api/app/branding');
    expect(calls[0]!.init?.cache).toBe('no-store');
  });

  it('falls back to the last brand seen when the API is unreachable, then to the default', async () => {
    const failing = (async () => {
      throw new TypeError('offline');
    }) as unknown as typeof fetch;
    expect((await loadBrand('', failing, memoryStorage({ [BRAND_STORAGE_KEY]: 'classic' }))).id).toBe('classic');
    expect((await loadBrand('', failing, memoryStorage())).id).toBe('maakum');
    expect((await loadBrand('', jsonFetch({ brand: 'unknown' }), memoryStorage())).id).toBe('maakum');
    expect((await loadBrand('', jsonFetch({}, 503), null)).id).toBe('maakum');
  });

  it('applies the brand to the document and remembers it', () => {
    const doc = document.implementation.createHTMLDocument('t');
    const storage = memoryStorage();
    applyBrand(BRANDS.maakum, doc, storage);
    expect(doc.documentElement.getAttribute('data-brand')).toBe('maakum');
    expect(doc.querySelector('link[rel="icon"]')!.getAttribute('href')).toBe('branding/maakum/favicon.svg');
    expect(doc.querySelector('meta[name="theme-color"]')!.getAttribute('content')).toBe('#0E1B3D');
    expect(storage.data[BRAND_STORAGE_KEY]).toBe('maakum');
    applyBrand(BRANDS.classic, doc, storage);
    expect(doc.documentElement.getAttribute('data-brand')).toBe('classic');
    expect(doc.querySelectorAll('link[rel="icon"]').length).toBe(1);
    expect(doc.querySelector('link[rel="icon"]')!.getAttribute('href')).toBe('favicon.svg');
  });

  it('builds document titles with the brand name', () => {
    expect(brandedTitle('Emergency inbox', "MA'AKUM")).toBe("Emergency inbox · MA'AKUM");
    expect(brandedTitle('', "MA'AKOM")).toBe("MA'AKOM");
    expect(brandedTitle(undefined, "MA'AKUM")).toBe("MA'AKUM");
  });

  it('keeps the chart palette to three validated series colours and no SOS colour', () => {
    for (const b of Object.values(BRANDS)) {
      expect(b.chart.series.length).toBe(3);
      expect(b.chart.series).not.toContain(b.map.critical);
    }
  });
});

describe('brand in components', () => {
  it('renders the arc-and-dot logo for maakum and the monogram for classic', () => {
    TestBed.configureTestingModule({ providers: [{ provide: BRAND, useValue: BRANDS.maakum }] });
    let fixture = TestBed.createComponent(BrandMarkComponent);
    fixture.componentRef.setInput('onDark', true);
    fixture.detectChanges();
    let el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('svg[data-testid="brand-logo"]')).not.toBeNull();
    expect(el.querySelector('circle')!.getAttribute('fill')).toBe('#FF5A4E');

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [{ provide: BRAND, useValue: BRANDS.classic }] });
    fixture = TestBed.createComponent(BrandMarkComponent);
    fixture.detectChanges();
    el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('svg')).toBeNull();
    expect(el.textContent).toContain('م');
  });

  it('substitutes {brand} in translations with the active brand name per language', async () => {
    TestBed.configureTestingModule({ providers: [{ provide: BRAND, useValue: BRANDS.maakum }] });
    const svc = TestBed.inject(I18nService);
    svc.useLoader(async (lang) => (lang === 'ar' ? { home: 'الصفحة الرئيسية لـ{brand}' } : { home: '{brand} home' }));
    await svc.setLanguage('en');
    expect(svc.t('home')).toBe("MA'AKUM home");
    expect(svc.t('home', { brand: 'X' })).toBe('X home');
    await svc.setLanguage('ar');
    expect(svc.t('home')).toBe('الصفحة الرئيسية لـمعكم');
  });
});
