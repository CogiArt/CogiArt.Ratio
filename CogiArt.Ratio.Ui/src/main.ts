// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Starts the Ratio web UI.
 */
import { kcStartApp } from '@cogiart/common/frame/outside';
import { AppComponent } from './app/app.component';
import { appConfig } from './app/app.config';

kcStartApp(AppComponent, appConfig, { panelOutside: true }).catch((error: unknown) => console.error(error));
