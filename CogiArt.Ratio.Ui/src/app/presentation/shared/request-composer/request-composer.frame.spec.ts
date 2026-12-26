// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcBarDockComponent, KcBarDockContentDirective } from '@cogiart/common/bar';
import { KC_FRAME_OUTSIDE, KcFrameAction, KcFrameOutside, KcOuterBarComponent } from '@cogiart/common/frame';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
import { beforeInput, inputEvent, pasteEvent } from '../../../testing/input-events.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RequestComposerComponent } from './request-composer.component';

@Component({
  imports: [KcBarDockComponent, KcBarDockContentDirective, RequestComposerComponent],
  template: `<kc-bar-dock role="conduct" roleName="Ratio">
    <ratio-request-composer *kcBarDockContent [docked]="true" (submitted)="sent.push($event)" />
  </kc-bar-dock>`,
})
class PageComponent {
  readonly sent: RequestSegment[][] = [];
}

describe('RequestComposerComponent with the bar drawn by a frame', () => {
  const state = signal<object | null>(null);
  /** Every bar in this test module hears the frame; only the app's answers. */
  const handlers = new Set<(action: KcFrameAction) => void>();
  let page: ComponentFixture<PageComponent>;
  let frame: ComponentFixture<KcOuterBarComponent>;

  const outside = {
    bar: (next: object | null) => state.set(next),
    onAction: (handler: (action: KcFrameAction) => void) => {
      handlers.add(handler);
      return () => handlers.delete(handler);
    },
  } as unknown as KcFrameOutside;

  const settle = async (): Promise<void> => {
    for (let round = 0; round < 3; round++) {
      page.detectChanges();
      TestBed.tick();
      await Promise.resolve();
      frame.componentRef.setInput('state', state());
      frame.detectChanges();
    }
  };
  const field = (): HTMLTextAreaElement => (frame.nativeElement as HTMLElement).querySelector('textarea')!;
  const own = (): HTMLTextAreaElement => (page.nativeElement as HTMLElement).querySelector('textarea')!;
  const type = async (text: string): Promise<void> => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value += text;
    field().dispatchEvent(inputEvent('insertText', text));
    await settle();
  };

  beforeEach(async () => {
    state.set(null);
    handlers.clear();
    TestBed.configureTestingModule({ providers: [ratioTestProviders(), { provide: KC_FRAME_OUTSIDE, useValue: outside }] });
    page = TestBed.createComponent(PageComponent);
    frame = TestBed.createComponent(KcOuterBarComponent);
    frame.componentInstance.asked.subscribe((command) => handlers.forEach((handler) => handler({ type: 'bar', command })));
    await settle();
  });

  it('sends what was typed and pasted in the frame’s field, with the pasted text still marked as pasted', async () => {
    await type('Summarise this: ');
    field().dispatchEvent(pasteEvent('PASTED'));
    await settle();
    await type('briefly');
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
    await settle();

    expect(page.componentInstance.sent).toEqual([
      [
        { kind: 'Speech', text: 'Summarise this: ' },
        { kind: 'Pasted', text: 'PASTED' },
        { kind: 'Speech', text: 'briefly' },
      ],
    ]);
  });

  it('keeps words that were recognised after the change to another app, and shows them here again', async () => {
    const composer = page.debugElement.query((node) => node.componentInstance instanceof RequestComposerComponent).componentInstance as RequestComposerComponent;
    frame.componentRef.setInput('state', null);
    frame.detectChanges();

    composer.speech.transcripts.next({ text: 'said before the change', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
    page.detectChanges();
    TestBed.tick();
    await settle();

    expect(own().value).toBe('said before the change');
    expect(field().value).toBe('said before the change');
  });

  it('marks its own bar as drawn elsewhere', () => {
    expect((page.nativeElement as HTMLElement).querySelector('kc-bar')!.classList).toContain('kc-bar-remote');
  });
});
