import { P, ROLES } from '../auth/permissions';

export interface NavItem {
  /** i18n key */
  label: string;
  icon: string;
  route: string;
  /** Visible when ANY of these permissions is granted. */
  permissions?: string[];
  /** Visible when the user has ANY of these roles. */
  roles?: string[];
  exact?: boolean;
}

export interface NavSection {
  id: string;
  /** i18n key */
  label: string;
  items: NavItem[];
}

/** Side navigation. Items are filtered by the server-granted permissions/roles from `/api/app/me`. */
export const NAVIGATION: NavSection[] = [
  {
    id: 'operations',
    label: 'nav.sections.operations',
    items: [
      { label: 'nav.opsDashboard', icon: 'dashboard', route: '/operations', exact: true, permissions: [P.Dashboards.Operations], roles: [ROLES.OperationsOfficer, ROLES.OperationsSupervisor, ROLES.MedicalEvacuationCoordinator, ROLES.SystemAdministrator] },
      { label: 'nav.inbox', icon: 'inbox', route: '/operations/inbox', permissions: [P.Cases.Acknowledge, P.Cases.ViewInternal], roles: [ROLES.OperationsOfficer, ROLES.OperationsSupervisor, ROLES.MedicalEvacuationCoordinator, ROLES.MedicalReviewer] },
      { label: 'nav.newCase', icon: 'plus', route: '/operations/new-case', permissions: [P.Cases.Create] }
    ]
  },
  {
    id: 'insurance',
    label: 'nav.sections.insurance',
    items: [
      { label: 'nav.insuranceDashboard', icon: 'dashboard', route: '/insurance', exact: true, permissions: [P.Dashboards.Insurance] },
      { label: 'nav.assignedCases', icon: 'folder', route: '/insurance/cases', permissions: [P.Insurance.Default] },
      { label: 'nav.gopRegister', icon: 'receipt', route: '/insurance/gops', permissions: [P.Insurance.Default] }
    ]
  },
  {
    id: 'embassy',
    label: 'nav.sections.embassy',
    items: [
      { label: 'nav.embassyDashboard', icon: 'dashboard', route: '/embassy', exact: true, permissions: [P.Dashboards.Embassy] },
      { label: 'nav.jurisdictionCases', icon: 'folder', route: '/embassy/cases', permissions: [P.Embassy.Default] },
      { label: 'nav.registerCase', icon: 'plus', route: '/embassy/new-case', permissions: [P.Embassy.CreateCase] }
    ]
  },
  {
    id: 'evacuation',
    label: 'nav.sections.evacuation',
    items: [{ label: 'nav.evacuationBoard', icon: 'plane', route: '/evacuation', exact: true, permissions: [P.Evacuation.Default] }]
  },
  {
    id: 'governance',
    label: 'nav.sections.governance',
    items: [
      { label: 'nav.executiveDashboard', icon: 'chart', route: '/governance', exact: true, permissions: [P.Governance.Default] },
      { label: 'nav.allCases', icon: 'folder', route: '/governance/cases', permissions: [P.Governance.Default], roles: [ROLES.GovernanceReviewer, ROLES.ExceptionalCoverageApprover, ROLES.Auditor, ROLES.OperationsSupervisor] },
      { label: 'nav.exceptional', icon: 'scale', route: '/governance/exceptional', permissions: [P.Exceptional.Default] },
      { label: 'nav.escalations', icon: 'alert', route: '/governance/escalations', permissions: [P.Governance.Default] },
      { label: 'nav.auditTrail', icon: 'shieldCheck', route: '/governance/audit', permissions: [P.Governance.Audit] },
      { label: 'nav.reports', icon: 'download', route: '/governance/reports', permissions: [P.Governance.Reports] }
    ]
  },
  {
    id: 'admin',
    label: 'nav.sections.admin',
    items: [
      { label: 'nav.users', icon: 'users', route: '/admin/users', permissions: [P.Admin.Users] },
      { label: 'nav.organizations', icon: 'building', route: '/admin/organizations', permissions: [P.Admin.Organizations] },
      { label: 'nav.permissionMatrix', icon: 'grid', route: '/admin/permissions', permissions: [P.Admin.Users] },
      { label: 'nav.settings', icon: 'settings', route: '/admin/settings', permissions: [P.Admin.Settings] },
      { label: 'nav.slaPolicies', icon: 'clock', route: '/admin/sla', permissions: [P.Admin.Settings] },
      { label: 'nav.insurers', icon: 'shield', route: '/admin/insurers', permissions: [P.Admin.Policies] },
      { label: 'nav.policy', icon: 'file', route: '/admin/policy', permissions: [P.Admin.Policies] },
      { label: 'nav.templates', icon: 'message', route: '/admin/templates', permissions: [P.Admin.Templates] },
      { label: 'nav.hospitals', icon: 'hospital', route: '/admin/hospitals', permissions: [P.Admin.ReferenceData] },
      { label: 'nav.exchangeRates', icon: 'currency', route: '/admin/exchange-rates', permissions: [P.Admin.ReferenceData] }
    ]
  },
  {
    id: 'demo',
    label: 'nav.sections.demo',
    items: [{ label: 'nav.simulator', icon: 'flask', route: '/simulator', permissions: [P.Simulator.Default] }]
  }
];

export interface AccessChecker {
  hasAny(permissions: readonly string[] | undefined | null): boolean;
  hasRole(...roles: string[]): boolean;
}

export function isNavItemVisible(item: NavItem, access: AccessChecker): boolean {
  if (item.permissions?.length && !access.hasAny(item.permissions)) return false;
  if (item.roles?.length && !access.hasRole(...item.roles)) return false;
  return true;
}

/** Filters the navigation for the current user (sections without visible items are dropped). Pure, unit tested. */
export function visibleNavigation(access: AccessChecker, sections: NavSection[] = NAVIGATION): NavSection[] {
  return sections
    .map((s) => ({ ...s, items: s.items.filter((i) => isNavItemVisible(i, access)) }))
    .filter((s) => s.items.length > 0);
}
