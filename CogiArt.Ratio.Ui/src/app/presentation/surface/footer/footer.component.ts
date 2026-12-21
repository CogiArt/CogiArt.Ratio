// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Footer of the signed-in pages with the link to the source code of Ratio (AGPL-3.0-only), which opens in a new tab without the opener.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';

@Component({
  selector: 'ratio-footer',
  imports: [TranslateModule],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FooterComponent {
  protected readonly sourceCodeUrl = SOURCE_CODE_URL;
}
