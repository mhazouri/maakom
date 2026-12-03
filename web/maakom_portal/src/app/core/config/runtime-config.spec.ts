import { loadRuntimeConfig, resolveRuntimeConfig } from './runtime-config';

describe('resolveRuntimeConfig', () => {
  it('uses the portal origin when apiBaseUrl/authority are empty (same-origin Docker deployment)', () => {
    const cfg = resolveRuntimeConfig({ apiBaseUrl: '', authority: '', clientId: 'Maakom_Portal' }, 'http://localhost:8080');
    expect(cfg.apiBaseUrl).toBe('http://localhost:8080');
    expect(cfg.authority).toBe('http://localhost:8080');
    expect(cfg.issuer).toBe('http://localhost:8080/');
    expect(cfg.clientId).toBe('Maakom_Portal');
    expect(cfg.requireHttps).toBe('remoteOnly');
  });

  it('strips trailing slashes and derives the OpenIddict issuer (trailing slash) from the authority', () => {
    const cfg = resolveRuntimeConfig({ apiBaseUrl: 'http://localhost:5080/', authority: 'http://localhost:5080//' }, 'http://localhost:4200');
    expect(cfg.apiBaseUrl).toBe('http://localhost:5080');
    expect(cfg.authority).toBe('http://localhost:5080');
    expect(cfg.issuer).toBe('http://localhost:5080/');
  });

  it('honours an explicit issuer, client id and requireHttps override', () => {
    const cfg = resolveRuntimeConfig({ issuer: 'https://id.example/', clientId: 'X', requireHttps: false }, 'https://portal.example');
    expect(cfg.issuer).toBe('https://id.example/');
    expect(cfg.clientId).toBe('X');
    expect(cfg.requireHttps).toBe(false);
  });

  it('tolerates a missing config object', () => {
    const cfg = resolveRuntimeConfig(null, 'http://h');
    expect(cfg).toEqual({ apiBaseUrl: 'http://h', authority: 'http://h', issuer: 'http://h/', clientId: 'Maakom_Portal', requireHttps: 'remoteOnly' });
  });
});

describe('loadRuntimeConfig', () => {
  it('fetches assets/config.json relative to the /portal/ base without caching', async () => {
    const calls: { url: string; init?: RequestInit }[] = [];
    const fakeFetch = (async (url: string, init?: RequestInit) => {
      calls.push({ url, init });
      return new Response(JSON.stringify({ apiBaseUrl: '', authority: '', clientId: 'Maakom_Portal' }), { status: 200 });
    }) as unknown as typeof fetch;
    const cfg = await loadRuntimeConfig(fakeFetch, 'http://localhost:8080/portal/', 'http://localhost:8080');
    expect(calls[0]!.url).toBe('http://localhost:8080/portal/assets/config.json');
    expect(calls[0]!.init?.cache).toBe('no-store');
    expect(cfg.apiBaseUrl).toBe('http://localhost:8080');
  });

  it('fails loudly when the configuration cannot be loaded', async () => {
    const fakeFetch = (async () => new Response('nope', { status: 404 })) as unknown as typeof fetch;
    await expect(loadRuntimeConfig(fakeFetch, 'http://h/portal/', 'http://h')).rejects.toThrow(/404/);
  });
});
