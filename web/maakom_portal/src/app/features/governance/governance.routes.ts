import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const GOVERNANCE_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { permissions: [P.Governance.Default] },
    loadComponent: () => import('./governance-dashboard.component').then((m) => m.GovernanceDashboardComponent),
    title: "Governance · MA'AKOM"
  },
  {
    path: 'cases',
    data: { mode: 'governance', permissions: [P.Governance.Default] },
    loadComponent: () => import('../cases/case-list.component').then((m) => m.CaseListComponent),
    title: "Cases · MA'AKOM"
  },
  {
    path: 'exceptional',
    data: { permissions: [P.Exceptional.Default] },
    loadComponent: () => import('./governance-pages').then((m) => m.ExceptionalQueueComponent),
    title: "Exceptional coverage · MA'AKOM"
  },
  {
    path: 'escalations',
    data: { permissions: [P.Governance.Default] },
    loadComponent: () => import('./governance-pages').then((m) => m.EscalationsComponent),
    title: "Escalations · MA'AKOM"
  },
  {
    path: 'audit',
    data: { permissions: [P.Governance.Audit] },
    loadComponent: () => import('./governance-pages').then((m) => m.AuditTrailComponent),
    title: "Audit trail · MA'AKOM"
  },
  {
    path: 'reports',
    data: { permissions: [P.Governance.Reports] },
    loadComponent: () => import('./governance-pages').then((m) => m.ReportsComponent),
    title: "Reports · MA'AKOM"
  }
];
