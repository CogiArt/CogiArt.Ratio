// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { answeredRun, CURRENT_URL, RUN_A, waitingRun, workingRun } from '../../../testing/run-fixtures.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { MainPageComponent } from './main-page.component';

describe('the main page inside the client shell', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;

  const setUp = (hosted = true): void => {
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [...ratioTestProviders(), conversationChannelProvider(channel), ...(hosted ? [hostedShellHost()] : [])],
    });
  };

  afterEach(() => {
    const http = TestBed.inject(HttpTestingController);
    http.match('/api/speech/status');
    http.verify();
  });

  function render(restores = false) {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.componentRef.setInput('restores', restores);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const find = (selector: string) => element.querySelector(selector) as HTMLElement | null;
    return { fixture, element, find };
  }

  const http = () => TestBed.inject(HttpTestingController);
  const read = () => http().expectOne((request) => request.url === '/api/runs/' + RUN_A);

  it('has no input of its own, so no microphone, and points to the bar while empty', () => {
    setUp();
    const { element, find } = render();

    expect(element.querySelector('ratio-request-composer, kc-bar, textarea, input')).toBeNull();
    expect(find('#ratio-chat-empty')?.textContent).toContain('ratio.panel.empty');
    expect(find('#ratio-chat-new')).not.toBeNull();
    expect(find('#ratio-chat-cancel')).toBeNull();
  });

  it.each(['accepted', 'cardWaiting'])('takes over the run the bar reports by %s', (event) => {
    setUp();
    const { fixture, find } = render();

    if (event === 'accepted') channel.accepted.next({ runId: RUN_A, continuedRunId: null });
    else channel.cardWaiting.next();
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(waitingRun(RUN_A, 1));
    fixture.detectChanges();

    expect(find('.ratio-confirm-approve')).not.toBeNull();
    expect(find('#ratio-chat-decide-first')).toBeNull();
  });

  it('leaves the bar run to the read on becoming visible while the window is hidden', () => {
    setUp();
    render(true);
    http().expectOne(CURRENT_URL).flush(null, { status: 204, statusText: 'No Content' });
    const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');

    channel.accepted.next({ runId: RUN_A, continuedRunId: null });
    http().expectNone(CURRENT_URL);

    visibility.mockRestore();
  });

  it('asks again when the bar reports a run while the first read is still out', () => {
    setUp();
    const { fixture, element } = render(true);
    const first = http().expectOne(CURRENT_URL);

    channel.accepted.next({ runId: RUN_A, continuedRunId: null });
    first.flush(null, { status: 204, statusText: 'No Content' });
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(answeredRun(RUN_A, 1, 'from the bar'));
    fixture.detectChanges();

    expect(element.textContent).toContain('from the bar');
  });

  it('shows that Ratio works and lets the owner cancel', () => {
    setUp();
    const { fixture, find } = render();
    fixture.componentInstance.runs.set([workingRun(RUN_A, 1)]);
    fixture.detectChanges();

    expect(find('#ratio-chat-working')?.textContent).toContain('ratio.chat.working');
    find('#ratio-chat-cancel')!.click();
    http().expectOne('/api/runs/' + RUN_A + '/cancel').flush(answeredRun(RUN_A, 1));
    fixture.detectChanges();

    expect(find('#ratio-chat-working')).toBeNull();
    expect(find('#ratio-chat-cancel')).toBeNull();
  });

  it('shows why something failed', () => {
    setUp();
    const { fixture, find } = render();
    fixture.componentInstance.runs.set([waitingRun(RUN_A, 1)]);
    fixture.detectChanges();

    find('#ratio-chat-cancel')!.click();
    http().expectOne('/api/runs/' + RUN_A + '/cancel').flush(null, { status: 500, statusText: 'Error' });
    fixture.detectChanges();

    expect(find('#ratio-chat-error')?.textContent).toContain('ratio.error.failed');
  });

  it('keeps its input in a plain browser and hears nothing of the bar', () => {
    setUp(false);
    const { find } = render();

    channel.accepted.next({ runId: RUN_A, continuedRunId: null });
    channel.cardWaiting.next();

    expect(find('#ratio-chat-input')).not.toBeNull();
    expect(find('#ratio-chat-cancel')).toBeNull();
    http().expectNone(CURRENT_URL);
  });
});
