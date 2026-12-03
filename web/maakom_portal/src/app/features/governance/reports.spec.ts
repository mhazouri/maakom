import { availableCsvReports } from './governance-pages';

describe('availableCsvReports', () => {
  it('hides the audit-trail export from users without the audit permission (the API would answer 403)', () => {
    expect(availableCsvReports(false)).toEqual(['cases', 'sla', 'gop', 'exceptional']);
  });

  it('offers the audit-trail export to auditors', () => {
    expect(availableCsvReports(true)).toContain('audit');
  });
});
