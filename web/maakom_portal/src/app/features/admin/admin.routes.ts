import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const ADMIN_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'users' },
  { path: 'users', data: { permissions: [P.Admin.Users] }, loadComponent: () => import('./admin-people').then((m) => m.AdminUsersComponent), title: 'Users' },
  {
    path: 'organizations',
    data: { permissions: [P.Admin.Organizations] },
    loadComponent: () => import('./admin-people').then((m) => m.AdminOrganizationsComponent),
    title: 'Organisations'
  },
  {
    path: 'permissions',
    data: { permissions: [P.Admin.Users] },
    loadComponent: () => import('./admin-people').then((m) => m.PermissionMatrixComponent),
    title: 'Permission matrix'
  },
  { path: 'settings', data: { permissions: [P.Admin.Settings] }, loadComponent: () => import('./admin-config').then((m) => m.AdminSettingsComponent), title: 'Settings' },
  { path: 'sla', data: { permissions: [P.Admin.Settings] }, loadComponent: () => import('./admin-config').then((m) => m.AdminSlaComponent), title: 'SLA policies' },
  { path: 'insurers', data: { permissions: [P.Admin.Policies] }, loadComponent: () => import('./admin-config').then((m) => m.AdminInsurersComponent), title: 'Insurers' },
  { path: 'policy', data: { permissions: [P.Admin.Policies] }, loadComponent: () => import('./admin-config').then((m) => m.AdminPolicyComponent), title: 'Insurance policy' },
  { path: 'templates', data: { permissions: [P.Admin.Templates] }, loadComponent: () => import('./admin-config').then((m) => m.AdminTemplatesComponent), title: 'Templates' },
  { path: 'hospitals', data: { permissions: [P.Admin.ReferenceData] }, loadComponent: () => import('./admin-config').then((m) => m.AdminHospitalsComponent), title: 'Hospitals' },
  {
    path: 'exchange-rates',
    data: { permissions: [P.Admin.ReferenceData] },
    loadComponent: () => import('./admin-config').then((m) => m.AdminExchangeRatesComponent),
    title: 'Exchange rates'
  }
];
