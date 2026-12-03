import { P, ROLES } from '../auth/permissions';
import { AccessChecker, visibleNavigation } from './navigation';

function access(permissions: string[], roles: string[]): AccessChecker {
  return {
    hasAny: (perms) => !perms || perms.some((p) => permissions.includes(p)),
    hasRole: (...r) => r.some((x) => roles.includes(x))
  };
}

const routes = (a: AccessChecker) => visibleNavigation(a).flatMap((s) => s.items.map((i) => i.route));

describe('visibleNavigation', () => {
  it('shows operations pages to an operations officer and hides administration and the simulator', () => {
    const r = routes(access([P.Dashboards.Operations, P.Cases.Default, P.Cases.Acknowledge, P.Cases.ViewInternal, P.Cases.Create], [ROLES.OperationsOfficer]));
    expect(r).toContain('/operations');
    expect(r).toContain('/operations/inbox');
    expect(r).not.toContain('/admin/users');
    expect(r).not.toContain('/simulator');
  });

  it('shows only insurance pages to an insurer', () => {
    const r = routes(access([P.Cases.Default, P.Insurance.Default, P.Dashboards.Insurance, P.Evacuation.Default], [ROLES.InsuranceOfficer]));
    expect(r).toEqual(expect.arrayContaining(['/insurance', '/insurance/cases', '/insurance/gops']));
    expect(r).not.toContain('/operations/inbox');
    expect(r).not.toContain('/governance');
  });

  it('drops empty sections', () => {
    const sections = visibleNavigation(access([P.Simulator.Default], [ROLES.SystemAdministrator]));
    expect(sections.every((s) => s.items.length > 0)).toBe(true);
  });
});
