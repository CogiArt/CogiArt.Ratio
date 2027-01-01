// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Routes of Ratio: first the page a browser comes back to from the house (without a guard and part of the start file, so that the answer in its
 * fragment reaches it as it came), then the sign-in and setup pages (lazy, each only for its session state) and the bar page /bar and the chat panel /panel (lazy, shell page guard, outside the shell: no header, footer or navigation) and the shell (lazy too, so the bar, the panel and the sign-in page do not load the whole frame) with its pages behind the
 * signed-in guard. The overview is the start after sign-in. The main page "Ratio" is part of the shell (it stays mounted, see ShellComponent), so its route has no component;
 * the memory page, the profile and the settings are lazy and ask before unsaved input is left. A change of the memory page's query parameter (one conversation or all) keeps the component but drops its cards, so its guards run then too. conversations/:id/about-me hands what a conversation says about the owner to the frame. The settings take the section to bring into view from the query parameter section.
 */
import { Routes } from '@angular/router';
import { KcConfirmPageComponent } from '@cogiart/common/confirm';
import { KcHouseReturnComponent } from '@cogiart/common/house-return';
import { setupRequiredGuard } from './application/session/setup-required.guard';
import { shellPageGuard } from './application/session/shell-page.guard';
import { signedInGuard } from './application/session/signed-in.guard';
import { signedOutGuard } from './application/session/signed-out.guard';
import { unsavedInputGuard } from './application/shell/unsaved-input.guard';
import { ABOUT_ME_ROUTE } from './domain/constants/about-me.constants';
import { AppPaths } from './domain/constants/app-paths.constants';

export const routes: Routes = [
  { path: AppPaths.FROM_HOUSE, component: KcHouseReturnComponent },
  // Without a guard: signed out, the confirmation says so itself.
  { path: AppPaths.CONFIRM, component: KcConfirmPageComponent },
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
    canActivate: [shellPageGuard],
    loadComponent: () => import('./presentation/bar/bar-page.component').then((m) => m.BarPageComponent),
  },
  {
    path: AppPaths.PANEL,
    canActivate: [shellPageGuard],
    loadComponent: () => import('./presentation/panel/panel-page.component').then((m) => m.PanelPageComponent),
  },
  {
    path: '',
    loadComponent: () => import('./presentation/surface/shell/shell.component').then((m) => m.ShellComponent),
    canActivate: [signedInGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: AppPaths.OVERVIEW },
      {
        path: AppPaths.OVERVIEW,
        loadComponent: () => import('./presentation/workplace/overview/overview-page.component').then((m) => m.OverviewPageComponent),
      },
      { path: AppPaths.RATIO, children: [] },
      {
        path: ABOUT_ME_ROUTE,
        loadComponent: () => import('./presentation/workplace/about-me/about-me-handover.component').then((m) => m.AboutMeHandoverComponent),
      },
      {
        path: AppPaths.MEMORY,
        canDeactivate: [unsavedInputGuard],
        runGuardsAndResolvers: 'paramsOrQueryParamsChange',
        loadComponent: () => import('./presentation/workplace/memory/memory-page.component').then((m) => m.MemoryPageComponent),
      },
      {
        path: AppPaths.PROFILE,
        canDeactivate: [unsavedInputGuard],
        loadComponent: () => import('./presentation/workplace/profile/profile-page.component').then((m) => m.ProfilePageComponent),
      },
      {
        path: AppPaths.SETTINGS,
        canDeactivate: [unsavedInputGuard],
        loadComponent: () => import('./presentation/workplace/settings/settings-page.component').then((m) => m.SettingsPageComponent),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
