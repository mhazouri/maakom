import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const GOVERNANCE_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { permissions: [P.Governance.Default] },
    loadComponent: () => import('./governance-dashboard.component').then((m) => m.GovernanceDashboardComponent),
    title: 'Governance'
  },
  {
    path: 'cases',
    data: { mode: 'governance', permissions: [P.Governance.Default] },
    loadComponent: () => import('../cases/case-list.component').then((m) => m.CaseListComponent),
    title: 'Cases'
  },
  {
    path: 'exceptional',
    data: { permissions: [P.Exceptional.Default] },
    loadComponent: () => import('./governance-pages').then((m) => m.ExceptionalQueueComponent),
    title: 'Exceptional coverage'
  },
  {
    path: 'escalations',
    data: { permissions: [P.Governance.Default] },
    loadComponent: () => import('./governance-pages').then((m) => m.EscalationsComponent),
    title: 'Escalations'
  },
  {
    path: 'audit',
    data: { permissions: [P.Governance.Audit] },
    loadComponent: () => import('./governance-pages').then((m) => m.AuditTrailComponent),
    title: 'Audit trail'
  },
  {
    path: 'reports',
    data: { permissions: [P.Governance.Reports] },
    loadComponent: () => import('./governance-pages').then((m) => m.ReportsComponent),
    title: 'Reports'
  }
];
