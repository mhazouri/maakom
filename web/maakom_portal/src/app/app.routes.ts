import { Routes } from '@angular/router';
import { authGuard, homeRedirectGuard, permissionGuard } from './core/auth/guards';
import { P } from './core/auth/permissions';
import { ShellComponent } from './layout/shell.component';
import { CitizenNoticePage, ForbiddenPage, NotFoundPage, NotificationsPage, WelcomePage } from './layout/pages';

export const routes: Routes = [
  { path: 'welcome', component: WelcomePage, title: "MA'AKOM" },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    canActivateChild: [permissionGuard],
    children: [
      { path: '', pathMatch: 'full', canActivate: [homeRedirectGuard], children: [] },
      {
        path: 'operations',
        data: { permissions: [P.Cases.Default] },
        loadChildren: () => import('./features/operations/operations.routes').then((m) => m.OPERATIONS_ROUTES)
      },
      {
        path: 'cases/:id',
        data: { permissions: [P.Cases.Default] },
        loadComponent: () => import('./features/cases/case-workspace.component').then((m) => m.CaseWorkspaceComponent)
      },
      {
        path: 'insurance',
        data: { permissions: [P.Insurance.Default] },
        loadChildren: () => import('./features/insurance/insurance.routes').then((m) => m.INSURANCE_ROUTES)
      },
      {
        path: 'embassy',
        data: { permissions: [P.Embassy.Default] },
        loadChildren: () => import('./features/embassy/embassy.routes').then((m) => m.EMBASSY_ROUTES)
      },
      {
        path: 'evacuation',
        data: { permissions: [P.Evacuation.Default] },
        loadComponent: () => import('./features/evacuation/evacuation-board.component').then((m) => m.EvacuationBoardComponent)
      },
      {
        path: 'governance',
        data: { permissions: [P.Governance.Default, P.Exceptional.Default] },
        loadChildren: () => import('./features/governance/governance.routes').then((m) => m.GOVERNANCE_ROUTES)
      },
      {
        path: 'admin',
        data: { permissions: [P.Admin.Default] },
        loadChildren: () => import('./features/admin/admin.routes').then((m) => m.ADMIN_ROUTES)
      },
      {
        path: 'simulator',
        data: { permissions: [P.Simulator.Default] },
        loadComponent: () => import('./features/simulator/simulator.component').then((m) => m.SimulatorComponent)
      },
      { path: 'notifications', component: NotificationsPage },
      { path: 'citizen', component: CitizenNoticePage },
      { path: 'forbidden', component: ForbiddenPage },
      { path: '**', component: NotFoundPage }
    ]
  }
];
