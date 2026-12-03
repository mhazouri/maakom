import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const INSURANCE_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { permissions: [P.Dashboards.Insurance] },
    loadComponent: () => import('./insurance.components').then((m) => m.InsuranceDashboardComponent),
    title: 'Insurance'
  },
  {
    path: 'cases',
    data: { mode: 'insurance' },
    loadComponent: () => import('../cases/case-list.component').then((m) => m.CaseListComponent),
    title: 'Assigned cases'
  },
  {
    path: 'gops',
    loadComponent: () => import('./insurance.components').then((m) => m.GopRegisterComponent),
    title: 'GOP register'
  }
];
