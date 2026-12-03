import { TestBed } from '@angular/core/testing';
import ar from '../../../i18n/ar.json';
import en from '../../../i18n/en.json';
import { Dictionary, I18nService, flattenDictionary, humanize, interpolate } from './i18n.service';

describe('i18n helpers', () => {
  it('flattens nested dictionaries', () => {
    expect(flattenDictionary({ a: { b: 'x', c: { d: 'y' } }, e: 'z' })).toEqual({ 'a.b': 'x', 'a.c.d': 'y', e: 'z' });
  });

  it('interpolates known placeholders and keeps unknown ones', () => {
    expect(interpolate('Case {ref} – {missing}', { ref: 'MAK-1' })).toBe('Case MAK-1 – {missing}');
  });

  it('humanizes enum values', () => {
    expect(humanize('InProgress')).toBe('In progress');
    expect(humanize('SLA_BREACH')).toBe('Sla breach');
  });

  it('has the same keys in Arabic and English', () => {
    const fe = Object.keys(flattenDictionary(en as Dictionary)).sort();
    const fa = Object.keys(flattenDictionary(ar as Dictionary)).sort();
    expect(fa).toEqual(fe);
    expect(fe.length).toBeGreaterThan(500);
  });
});

describe('I18nService', () => {
  it('switches language and document direction at runtime', async () => {
    TestBed.configureTestingModule({});
    const svc = TestBed.inject(I18nService);
    svc.useLoader(async (lang) => (lang === 'ar' ? { hello: 'مرحبا' } : { hello: 'Hello' }));
    await svc.setLanguage('en');
    expect(svc.t('hello')).toBe('Hello');
    expect(document.documentElement.getAttribute('dir')).toBe('ltr');
    await svc.setLanguage('ar');
    expect(svc.t('hello')).toBe('مرحبا');
    expect(svc.dir()).toBe('rtl');
    expect(document.documentElement.getAttribute('dir')).toBe('rtl');
    expect(svc.pick('English', 'عربي')).toBe('عربي');
  });
});
