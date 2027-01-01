// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, RouterOutlet, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { KC_CONFIRM_PAGE_PATH, KcConfirmPageComponent } from '@cogiart/common/confirm';
import { KcHouseReturnComponent } from '@cogiart/common/house-return';
import { signedInGuard } from './application/session/signed-in.guard';
import { routes } from './app.routes';
import { AppPaths } from './domain/constants/app-paths.constants';
import { KC_CONFIRM_SIGN_IN_PAGE } from '@cogiart/common/confirm';
import { appConfig } from './app.config';
import { LOGIN_URL } from './domain/constants/app-paths.constants';

@Component({ selector: 'ratio-shell-stub', imports: [RouterOutlet], template: '<router-outlet />' })
class ShellStubComponent {}

@Component({ selector: 'ratio-settings-stub', template: '{{ section() }} {{ connection() }}' })
class SettingsStubComponent {
  readonly section = input<string>();
  readonly connection = input<string>();
}

describe('routes', () => {
  it('answers /from-house first, at once and without a guard', () => {
    expect(routes[0]).toEqual({ path: 'from-house', component: KcHouseReturnComponent });
  });

  it('shows the confirmation at the address of CogiArt.Common, at once, outside the shell and without a guard', () => {
    expect(routes.find((route) => route.path === KC_CONFIRM_PAGE_PATH)).toEqual({ path: 'modal/confirm', component: KcConfirmPageComponent });
  });

  const shell = routes.find((route) => route.path === '' && route.children !== undefined);
  const inShell = shell?.children ?? [];

  it('opens the overview at the start, behind the sign-in like every page of the shell', () => {
    expect(shell?.canActivate).toEqual([signedInGuard]);
    expect(inShell.find((route) => route.path === '')?.redirectTo).toBe(AppPaths.OVERVIEW);
    expect(inShell.find((route) => route.path === AppPaths.OVERVIEW)?.loadComponent).toBeDefined();
    expect(routes.filter((route) => route.path === AppPaths.OVERVIEW)).toEqual([]);
  });

  it.each([AppPaths.BAR, AppPaths.PANEL])('keeps /%s for the desktop client', (path) => {
    expect(routes.find((route) => route.path === path)?.loadComponent).toBeDefined();
  });

  it.each([AppPaths.RATIO, AppPaths.MEMORY, AppPaths.PROFILE, AppPaths.SETTINGS])('keeps the address /%s', (path) => {
    expect(inShell.some((route) => route.path === path)).toBe(true);
  });

  it('brings section and connection of a direct call to the settings through the shell that loads on demand', async () => {
    const settings = inShell.find((route) => route.path === AppPaths.SETTINGS)!;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '', component: ShellStubComponent, children: [{ ...settings, canDeactivate: [], loadComponent: async () => SettingsStubComponent }] }], withComponentInputBinding()),
      ],
    });
    const harness = await RouterTestingHarness.create('/settings?section=mcp-client&connection=c1');

    expect(harness.routeNativeElement?.textContent).toBe('mcp-client c1');
  });

  it('names the sign-in page to the confirmation page', () => {
    expect(appConfig.providers).toContainEqual({ provide: KC_CONFIRM_SIGN_IN_PAGE, useValue: LOGIN_URL });
  });
});
