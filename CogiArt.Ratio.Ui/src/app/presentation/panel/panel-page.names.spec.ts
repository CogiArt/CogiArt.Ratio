// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { fakeArgumentsLayout } from '../../testing/arguments-layout.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { mountRatioApp } from '../../testing/ratio-app.testing';
import { fakeShellSignals, shellSignalsProvider } from '../../testing/shell-host.testing';

const RUN = '11111111-1111-1111-1111-111111111111';

const named: RunView = {
  id: RUN,
  status: 'Answered',
  stopReason: 'None',
  messages: [{ role: 'Assistant', text: 'NAME-4821 wrote, NAME-4822 did not.', segments: [] }],
  messageCount: 1,
  pending: [],
  notices: [],
  callNotices: [],
  memory: EMPTY_RUN_MEMORY,
  names: { 'NAME-4821': 'Vera Testname' },
};

describe('names in the chat panel of a window that draws card and head', () => {
  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
  });

  afterEach(() => restoreLayout());

  it('shows the name in place of the placeholder and no placeholder', async () => {
    const chat = { close: vi.fn(), open: vi.fn(), panel: vi.fn() };
    TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: { chat, report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false } });
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/panel?order=' + RUN, [
      shellSignalsProvider(fakeShellSignals()),
      conversationChannelProvider(fakeConversationChannel()),
    ]);
    const http = TestBed.inject(HttpTestingController);
    for (const request of http.match('/api/runs/current')) request.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne((request) => request.url === '/api/runs/' + RUN).flush(named);
    TestBed.tick();
    app.fixture.detectChanges();
    await app.fixture.whenStable();

    const log = app.element.querySelector('ratio-conversation-log')!.textContent ?? '';
    expect(log).toContain('Vera Testname wrote');
    expect(log).not.toContain('NAME-482');
  });
});
