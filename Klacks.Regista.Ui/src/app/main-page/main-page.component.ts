// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Main page "Regista" of slice S0: an empty chat area and a note that the orchestration follows in S2. It sends nothing and calls no
 * tool; the input is disabled until the orchestration loop exists.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'regista-main-page',
  imports: [TranslateModule],
  templateUrl: './main-page.component.html',
  styleUrl: './main-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainPageComponent {}
