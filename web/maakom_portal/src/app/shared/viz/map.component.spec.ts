import { groupByCountry, leafletApi } from './map.component';

describe('map component helpers', () => {
  it('uses the Leaflet API on default when the bundler wraps the CommonJS module (production build)', () => {
    const api = { map: () => 'map' } as unknown as typeof import('leaflet');
    expect(leafletApi({ default: api })).toBe(api);
  });

  it('uses the namespace itself when it already exposes the API (tests, ESM builds)', () => {
    const api = { map: () => 'map' } as unknown as typeof import('leaflet');
    expect(leafletApi(api)).toBe(api);
  });

  it('groups markers per country for the offline list, most cases first', () => {
    const groups = groupByCountry([
      { id: '1', lat: 0, lng: 0, tone: 'critical', countryCode: 'FR', countryName: 'France' },
      { id: '2', lat: 0, lng: 0, tone: 'normal', countryCode: 'GB', countryName: 'United Kingdom' },
      { id: '3', lat: 0, lng: 0, tone: 'normal', countryCode: 'FR', countryName: 'France' }
    ] as never);
    expect(groups[0]).toEqual({ code: 'FR', name: 'France', count: 2, critical: 1 });
    expect(groups[1]!.code).toBe('GB');
  });
});
