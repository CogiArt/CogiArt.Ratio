// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import de from '../../../../i18n/de.json';
import en from '../../../../i18n/en.json';
import fr from '../../../../i18n/fr.json';
import it_ from '../../../../i18n/it.json';
import { UnheardWarningsService } from '../../../application/speech/unheard-warnings.service';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { answeredRun, CARD_A, RUN_A, RUN_B, waitingRun } from '../../../testing/run-fixtures.testing';
import { OTHER_RECORDING_TIMEOUT_MS } from '../../../domain/constants/voice.constants';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

describe('a warning nobody heard, in the conversation', () => {
  const calls = [warningLine('WarningsFailed'), warningLine('WarningsFound', [officialWarning()])];

  function render(spokenReplies = true) {
    const channel = fakeConversationChannel();
    const output = fakeSpeechOutput(spokenReplies);
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent],
      providers: [...ratioTestProviders(), provideRouter([]), RunConversationService, conversationChannelProvider(channel), speechOutputProvider(output)],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('de', de);
    translate.use('de');
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const show = (): void => {
      TestBed.tick();
      fixture.detectChanges();
    };
    return { channel, output, show, fixture, element: fixture.nativeElement as HTMLElement, conversation: TestBed.inject(RunConversationService) };
  }
  const hints = (element: HTMLElement): HTMLElement[] => [...element.querySelectorAll<HTMLElement>('.ratio-unheard')];
  const button = (element: HTMLElement): HTMLButtonElement | null => element.querySelector('.ratio-unheard button');

  it('says so once under the last warnings line of that run, calmly, and offers to read it', () => {
    const { channel, conversation, element, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    conversation.append({ ...answeredRun(RUN_B, 1, 'Other.'), calls });
    show();
    expect(hints(element)).toEqual([]);

    channel.warningUnheard.next(RUN_A);
    show();

    expect(hints(element)).toHaveLength(1);
    expect(hints(element)[0].querySelector('span')?.textContent).toBe('Nicht vorgelesen.');
    expect(button(element)?.textContent).toBe('Vorlesen');
    expect(hints(element)[0].closest('ratio-unheard-warning')?.previousElementSibling?.tagName).toBe('RATIO-OFFICIAL-WARNINGS');
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(document.activeElement).toBe(document.body);
  });

  it('reads the warning on a click, offers to stop meanwhile, and goes once it was played', () => {
    const { channel, conversation, element, output, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    channel.warningUnheard.next(RUN_A);
    show();
    const toggle = vi.spyOn(TestBed.inject(UnheardWarningsService), 'toggle').mockImplementation(() => output.readingKey.set('ratio-unheard-warning:' + RUN_A));

    button(element)?.click();
    show();
    expect(toggle).toHaveBeenCalledTimes(1);
    expect(button(element)?.textContent?.trim()).toBe(de['ratio.voice.stop']);

    channel.warningPlayed.next(RUN_A);
    show();
    expect(hints(element)).toEqual([]);
  });

  it('locks the button while a microphone is open, in another window or in this one, and frees it again', () => {
    vi.useFakeTimers();
    try {
      const { channel, conversation, element, show } = render();
      const recorder = '11111111-1111-4111-8111-111111111111';
      const locked = (): boolean | undefined => {
        show();
        return button(element)?.disabled;
      };
      conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
      channel.warningUnheard.next(RUN_A);
      expect(locked()).toBe(false);

      channel.recordingStarted.next(recorder);
      expect(locked()).toBe(true);
      channel.recordingEnded.next(recorder);
      expect(locked()).toBe(false);

      channel.recordingStarted.next(recorder);
      expect(locked()).toBe(true);
      vi.advanceTimersByTime(OTHER_RECORDING_TIMEOUT_MS);
      expect(locked()).toBe(false);

      const here = signal(false);
      TestBed.inject(UnheardWarningsService).watchRecording(here);
      expect(locked()).toBe(false);
      here.set(true);
      expect(locked()).toBe(true);
    } finally {
      vi.useRealTimers();
    }
  });

  it('never locks the button that stops the reading', () => {
    const { channel, conversation, element, output, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    channel.warningUnheard.next(RUN_A);
    channel.recordingStarted.next('11111111-1111-4111-8111-111111111111');
    output.readingKey.set('ratio-unheard-warning:' + RUN_A);
    show();

    expect(button(element)?.disabled).toBe(false);
  });

  it('shows nothing while spoken replies are off', () => {
    const { channel, conversation, element, show } = render(false);
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    channel.warningUnheard.next(RUN_A);
    show();

    expect(hints(element)).toEqual([]);
  });

  it('holds the buttons of a waiting card when the hint above it comes and when it goes', () => {
    const { channel, conversation, show } = render();
    conversation.append({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    show();
    const hold = vi.spyOn(conversation, 'holdCards');
    show();
    expect(hold).not.toHaveBeenCalled();

    channel.warningUnheard.next(RUN_A);
    show();
    expect(hold).toHaveBeenCalled();
    hold.mockClear();
    channel.warningPlayed.next(RUN_A);
    show();
    expect(hold).toHaveBeenCalled();
  });

  it('stops the reading when the conversation leaves the window', () => {
    const { conversation, fixture, output, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    show();
    output.readingKey.set('ratio-unheard-warning:' + RUN_A);

    fixture.destroy();

    expect(output.stop).toHaveBeenCalled();
  });

  it('stops the reading when its run leaves the conversation of this window, not when another one does', () => {
    const { conversation, output, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    show();
    output.readingKey.set('ratio-unheard-warning:' + RUN_B);
    conversation.reset();
    show();
    expect(output.stop).not.toHaveBeenCalled();

    conversation.append({ ...answeredRun(RUN_A, 1, 'See above.'), calls });
    show();
    output.readingKey.set('ratio-unheard-warning:' + RUN_A);
    conversation.reset();
    show();
    expect(output.stop).toHaveBeenCalledTimes(1);
  });

  it('has its words in four languages', () => {
    const words = [de, en, fr, it_].map((texts) => [texts['ratio.voice.warning-unheard'], texts['ratio.voice.read-warning']]);

    expect(words[0]).toEqual(['Nicht vorgelesen.', 'Vorlesen']);
    expect(new Set(words.flat()).size).toBe(8);
  });
});
