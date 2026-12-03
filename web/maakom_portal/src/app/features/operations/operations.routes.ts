import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const OPERATIONS_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { permissions: [P.Dashboards.Operations] },
    loadComponent: () => import('./operations-dashboard.component').then((m) => m.OperationsDashboardComponent),
    title: "Operations · MA'AKOM"
  },
  {
    path: 'inbox',
    data: { mode: 'ops', permissions: [P.Cases.ViewInternal, P.Cases.Acknowledge] },
    loadComponent: () => import('../cases/case-list.component').then((m) => m.CaseListComponent),
    title: "Emergency inbox · MA'AKOM"
  },
  {
    path: 'new-case',
    data: { mode: 'ops', permissions: [P.Cases.Create] },
    loadComponent: () => import('../cases/case-create.component').then((m) => m.CaseCreateComponent),
    title: "New case · MA'AKOM"
  }
];
