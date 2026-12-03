import { Routes } from '@angular/router';
import { P } from '../../core/auth/permissions';

export const ADMIN_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'users' },
  { path: 'users', data: { permissions: [P.Admin.Users] }, loadComponent: () => import('./admin-people').then((m) => m.AdminUsersComponent), title: "Users · MA'AKOM" },
  {
    path: 'organizations',
    data: { permissions: [P.Admin.Organizations] },
    loadComponent: () => import('./admin-people').then((m) => m.AdminOrganizationsComponent),
    title: "Organisations · MA'AKOM"
  },
  {
    path: 'permissions',
    data: { permissions: [P.Admin.Users] },
    loadComponent: () => import('./admin-people').then((m) => m.PermissionMatrixComponent),
    title: "Permission matrix · MA'AKOM"
  },
  { path: 'settings', data: { permissions: [P.Admin.Settings] }, loadComponent: () => import('./admin-config').then((m) => m.AdminSettingsComponent), title: "Settings · MA'AKOM" },
  { path: 'sla', data: { permissions: [P.Admin.Settings] }, loadComponent: () => import('./admin-config').then((m) => m.AdminSlaComponent), title: "SLA policies · MA'AKOM" },
  { path: 'insurers', data: { permissions: [P.Admin.Policies] }, loadComponent: () => import('./admin-config').then((m) => m.AdminInsurersComponent), title: "Insurers · MA'AKOM" },
  { path: 'policy', data: { permissions: [P.Admin.Policies] }, loadComponent: () => import('./admin-config').then((m) => m.AdminPolicyComponent), title: "Insurance policy · MA'AKOM" },
  { path: 'templates', data: { permissions: [P.Admin.Templates] }, loadComponent: () => import('./admin-config').then((m) => m.AdminTemplatesComponent), title: "Templates · MA'AKOM" },
  { path: 'hospitals', data: { permissions: [P.Admin.ReferenceData] }, loadComponent: () => import('./admin-config').then((m) => m.AdminHospitalsComponent), title: "Hospitals · MA'AKOM" },
  {
    path: 'exchange-rates',
    data: { permissions: [P.Admin.ReferenceData] },
    loadComponent: () => import('./admin-config').then((m) => m.AdminExchangeRatesComponent),
    title: "Exchange rates · MA'AKOM"
  }
];
