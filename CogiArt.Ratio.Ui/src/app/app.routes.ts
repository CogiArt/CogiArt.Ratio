// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Routes of Ratio: the sign-in and setup pages (lazy, each only for its session state) and the bar page /bar (lazy, bar guard, outside the shell: no header, footer or navigation) and the shell with its pages behind the
 * signed-in guard. The main page "Ratio" is part of the shell (it stays mounted, see ShellComponent), so its route has no component;
 * the memory page and the settings are lazy. The settings take the section to bring into view from the query parameter section.
 */
import { Routes } from '@angular/router';
import { barGuard } from './application/session/bar.guard';
import { setupRequiredGuard } from './application/session/setup-required.guard';
import { signedInGuard } from './application/session/signed-in.guard';
import { signedOutGuard } from './application/session/signed-out.guard';
import { AppPaths } from './domain/constants/app-paths.constants';
import { ShellComponent } from './presentation/surface/shell/shell.component';

export const routes: Routes = [
  {
    path: AppPaths.LOGIN,
    canActivate: [signedOutGuard],
    loadComponent: () => import('./presentation/auth/login/login-page.component').then((m) => m.LoginPageComponent),
  },
  {
    path: AppPaths.SETUP,
    canActivate: [setupRequiredGuard],
    loadComponent: () => import('./presentation/auth/setup/setup-page.component').then((m) => m.SetupPageComponent),
  },
  {
    path: AppPaths.BAR,
    canActivate: [barGuard],
    loadComponent: () => import('./presentation/bar/bar-page.component').then((m) => m.BarPageComponent),
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [signedInGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: AppPaths.RATIO },
      { path: AppPaths.RATIO, children: [] },
      {
        path: AppPaths.MEMORY,
        loadComponent: () => import('./presentation/workplace/memory/memory-page.component').then((m) => m.MemoryPageComponent),
      },
      {
        path: AppPaths.SETTINGS,
        loadComponent: () => import('./presentation/workplace/settings/settings-page.component').then((m) => m.SettingsPageComponent),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
