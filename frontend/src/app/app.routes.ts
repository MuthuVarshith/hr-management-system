import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login').then((m) => m.Login),
  },
  {
    path: '',
    loadComponent: () => import('./shell').then((m) => m.Shell),
    canActivate: [authGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        loadComponent: () => import('./pages/dashboard').then((m) => m.Dashboard),
      },
      {
        path: 'employees',
        loadComponent: () => import('./pages/employees').then((m) => m.Employees),
      },
      {
        path: 'departments',
        loadComponent: () => import('./pages/departments').then((m) => m.Departments),
      },
      {
        path: 'leave',
        loadComponent: () => import('./pages/my-leave').then((m) => m.MyLeave),
      },
      {
        path: 'attendance',
        loadComponent: () => import('./pages/attendance').then((m) => m.Attendance),
      },
      {
        // Additionally restricted to the roles the API would accept.
        path: 'approvals',
        canActivate: [roleGuard('HR', 'Admin')],
        loadComponent: () => import('./pages/approvals').then((m) => m.Approvals),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
