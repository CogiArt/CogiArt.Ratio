// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notices about missing connections or a missing model, a missing model first, because without it nothing answers. Where the page can
 * lead to the settings each has a button that names the section that fixes it; elsewhere the text stands alone. Where the owner signs in for
 * all apps the missing model names the shared settings, because the default model is chosen there.
 * @param notices - The notices of the newest run
 * @param linkable - True where the button may be offered (not in a window of the client shell that must not leave its page)
 * @param openSettings - Emits the settings section a button opens
 * @param warningSign - True puts a warning sign before each notice, as in the bell's panel
 */
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { kcSessionKind, KcSessionKindValue } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { FIRST_NOTICE_KIND, NO_MODEL_AT_HOUSE_KEY, NOTICE_KEYS, NoticeSection, NOTICE_LINK_KEYS, NOTICE_SECTIONS } from '../../../domain/constants/run.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { ConnectionNotice } from '../../../domain/models/runs/connection-notice.interface';
import { waitingSentences } from '../../../domain/helpers/waiting-sentences.helper';
import { WaitingSentence } from '../../../domain/models/runs/waiting-sentence.interface';

@Component({
  selector: 'ratio-connection-notices',
  imports: [TranslateModule, FaIconComponent],
  templateUrl: './connection-notices.component.html',
  styleUrl: './connection-notices.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConnectionNoticesComponent {
  readonly notices = input.required<readonly ConnectionNotice[]>();
  readonly linkable = input(true);
  readonly openSettings = output<SettingsSection>();
  readonly warningSign = input(false);
  protected readonly warningIcon = faTriangleExclamation;

  readonly ordered = computed(() =>
    [...this.notices()].sort((a, b) => Number(b.kind === FIRST_NOTICE_KIND) - Number(a.kind === FIRST_NOTICE_KIND)),
  );

  /** Two notices that lead to the same place share one way there. */
  lastOfSection(index: number): boolean {
    const section = this.noticeSection(this.ordered()[index]);
    return !this.ordered().slice(index + 1).some((later) => this.noticeSection(later) === section);
  }

  noticeSection(notice: ConnectionNotice): NoticeSection {
    return NOTICE_SECTIONS[notice.kind];
  }

  noticeLinkKey(notice: ConnectionNotice): string {
    return NOTICE_LINK_KEYS[this.noticeSection(notice)];
  }

  protected waiting(notice: ConnectionNotice): WaitingSentence[] {
    return waitingSentences(notice.app, notice.tools ?? []);
  }

  noticeKey(notice: ConnectionNotice): string {
    return notice.kind === FIRST_NOTICE_KIND && kcSessionKind() !== KcSessionKindValue.OWN ? NO_MODEL_AT_HOUSE_KEY : NOTICE_KEYS[notice.kind];
  }
}
