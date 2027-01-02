// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { KcShellBridgeService, KcShellHostService, KcShellMessage } from '@cogiart/common/core';
import { PageShowService } from './page-show.service';

describe('PageShowService', () => {
  let answer: (message: KcShellMessage) => void = () => undefined;

  const service = (hosted = false): PageShowService => {
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: KcShellHostService, useValue: { isHosted: () => hosted } },
        { provide: KcShellBridgeService, useValue: { onMessage: (handler: (message: KcShellMessage) => void) => ((answer = handler), () => undefined) } },
      ],
    });
    return TestBed.inject(PageShowService);
  };

  it('reaches only its own pages in a plain window', () => {
    const pages = service();

    expect(pages.reach()).toBe('Own');
    expect(pages.offered({ role: 'conduct', page: 'memory', jump: true })).toBe(true);
    expect(pages.offered({ role: 'listen', page: 'notes', jump: true })).toBe(false);
  });

  it('goes to an own page by the router', () => {
    const pages = service();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    pages.show({ role: 'conduct', page: 'about-me', jump: true }, 'run');

    expect(navigate).toHaveBeenCalledWith('/profile');
  });

  it('does not move by itself while the person is typing', () => {
    const pages = service();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const field = document.body.appendChild(document.createElement('textarea'));
    field.value = 'half a sentence';
    field.focus();

    pages.show({ role: 'conduct', page: 'memory', jump: true }, 'run', true);

    expect(navigate).not.toHaveBeenCalled();
    field.remove();
  });

  it('counts a refusal only for the last wish', () => {
    const pages = service();
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    pages.show({ role: 'conduct', page: 'memory', jump: true }, 'first');
    pages.show({ role: 'conduct', page: 'overview', jump: true }, 'second');

    answer({ type: 'show-result', role: 'conduct', page: 'memory', status: 'refused', reason: 'unavailable' });
    expect(pages.note('second')).toBeNull();
    expect(pages.note('first')).toBeNull();

    answer({ type: 'show-result', role: 'conduct', page: 'overview', status: 'refused', reason: 'not-front' });
    expect(pages.note('second')).toBe('ratio.guide.failed');
  });

  it('waits for the voice before a move nobody clicked, and says why it stayed', async () => {
    const pages = service();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    let read: () => void = () => undefined;
    pages.holdFor(() => new Promise<void>((resolve) => (read = resolve)));

    const shown = pages.show({ role: 'conduct', page: 'memory', jump: true }, 'run', true);
    expect(navigate).not.toHaveBeenCalled();
    read();
    await shown;
    expect(navigate).toHaveBeenCalledWith('/memory');

    const field = document.body.appendChild(document.createElement('textarea'));
    field.value = 'half a sentence';
    field.focus();
    const held = pages.show({ role: 'conduct', page: 'overview', jump: true }, 'other', true);
    read();
    await held;
    expect(pages.note('other')).toBe('ratio.guide.stayed');
    field.remove();
  });
});
