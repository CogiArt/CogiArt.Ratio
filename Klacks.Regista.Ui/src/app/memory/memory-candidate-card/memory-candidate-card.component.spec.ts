// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { MemoryOverview } from '../memory-overview.interface';
import { CANDIDATE_ID, ITEM_ID, memoryCandidate, memoryItem, memoryOverview } from '../../testing/memory-fixtures.testing';
import { registaTestProviders } from '../../testing/regista-test-providers.testing';
import { MemoryCandidateCardComponent } from './memory-candidate-card.component';

describe('MemoryCandidateCardComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryCandidateCardComponent], providers: registaTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(candidate = memoryCandidate()) {
    const fixture = TestBed.createComponent(MemoryCandidateCardComponent);
    fixture.componentRef.setInput('candidate', candidate);
    const changed: MemoryOverview[] = [];
    fixture.componentInstance.changed.subscribe((overview) => changed.push(overview));
    fixture.detectChanges();
    const reloaded: MemoryOverview[] = [];
    fixture.componentInstance.reloaded.subscribe((overview) => reloaded.push(overview));
    return { fixture, element: fixture.nativeElement as HTMLElement, changed, reloaded };
  }

  it('shows the English text and the owner original sentence beside it', () => {
    const { element } = render();

    expect(element.querySelector('.regista-memory-text')?.textContent).toContain('Keep answers short.');
    expect(element.querySelector('.regista-memory-original')?.textContent).toContain('Antworte immer kurz.');
    expect(element.querySelector('.regista-memory-kind')?.textContent).toContain('regista.memory.kind.preference');
  });

  it('shows the text of the item a change proposal replaces and no line otherwise', () => {
    const { element } = render(memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Address customers formally.' }));

    expect(element.querySelector('.regista-memory-replaces')?.textContent).toContain('regista.memory.replaces');
    expect(element.querySelector('.regista-memory-replaces')?.textContent).toContain('Address customers formally.');
    expect(render().element.querySelector('.regista-memory-replaces')).toBeNull();
    expect(render(memoryCandidate({ replacesItemId: ITEM_ID, replacesText: null })).element.querySelector('.regista-memory-replaces')).toBeNull();
  });

  it('accepts the candidate text', () => {
    const { element, changed } = render();
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ decision: 'Accept', text: null });
    request.flush(memoryOverview());
    expect(changed.length).toBe(1);
  });

  it('names the card by its text and every button by its action and the card text', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'regista.memory.action-for': '{{action}}: {{text}}',
      'regista.memory.accept': 'Keep',
      'regista.memory.change': 'Change',
      'regista.memory.reject': 'Reject',
      'regista.memory.delete': 'Delete',
      'regista.memory.save': 'Save',
      'regista.memory.cancel-edit': 'Cancel',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element } = render();
    const card = element.querySelector('.regista-memory-card') as HTMLElement;

    expect(card.getAttribute('role')).toBe('group');
    expect(card.getAttribute('aria-label')).toBe('Keep answers short.');
    const labels = () => Array.from(element.querySelectorAll('button')).map((button) => button.getAttribute('aria-label'));
    expect(labels()).toEqual(['Keep: Keep answers short.', 'Change: Keep answers short.', 'Reject: Keep answers short.']);

    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(labels()).toEqual(['Save: Keep answers short.', 'Cancel: Keep answers short.']);
  });

  it('names a rejected card and its delete button', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'regista.memory.action-for': '{{action}}: {{text}}', 'regista.memory.delete': 'Delete' });
    await firstValueFrom(translate.use('en'));
    const { element } = render(memoryCandidate({ status: 'Rejected' }));

    expect(element.querySelector('.regista-memory-delete')?.getAttribute('aria-label')).toBe('Delete: Keep answers short.');
  });

  it('shows the full-memory text with the pointer under a run and the text without it on the memory page', () => {
    const shown = (onPage: boolean) => {
      const { fixture, element } = render();
      fixture.componentRef.setInput('onPage', onPage);
      fixture.detectChanges();
      (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController)
        .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
        .flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
      fixture.detectChanges();
      return element.querySelector('.regista-memory-error')?.textContent?.trim();
    };

    expect(shown(false)).toBe('regista.memory.error.full');
    expect(shown(true)).toBe('regista.memory.error.full-on-page');
  });

  it('cancels the pending decision when the card is destroyed', () => {
    const { fixture, element, changed } = render();
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    expect(changed.length).toBe(0);
  });

  it('changes the text and sends exactly what the owner wrote', () => {
    const { fixture, element } = render();
    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.regista-memory-edit') as HTMLTextAreaElement;
    expect(edit.value).toBe('Keep answers short.');
    edit.value = 'Antworte höchstens in drei Sätzen.';
    edit.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
    expect(request.request.body).toEqual({ decision: 'Change', text: 'Antworte höchstens in drei Sätzen.' });
    request.flush(memoryOverview());
  });

  it('counts the characters of the edit field against the limit and ties the count to the field', () => {
    const { fixture, element } = render();
    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.regista-memory-edit') as HTMLTextAreaElement;
    const counter = element.querySelector('.regista-memory-counter') as HTMLElement;

    expect(counter.textContent?.trim()).toBe('19 / 300');
    expect(edit.getAttribute('maxlength')).toBe('300');
    expect(edit.getAttribute('aria-describedby')).toContain(counter.id);
    edit.value = 'Short.';
    edit.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(counter.textContent?.trim()).toBe('6 / 300');
    expect(counter.hasAttribute('aria-live')).toBe(false);
  });

  it('rejects the candidate and shows the refusal text of the server', () => {
    const { fixture, element, changed } = render();
    (element.querySelector('.regista-memory-reject') as HTMLButtonElement).click();

    TestBed.inject(HttpTestingController)
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'NotAllowed' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(changed.length).toBe(0);
    expect(element.querySelector('.regista-memory-error')?.textContent).toContain('regista.memory.error.not-allowed');
  });

  it('reloads the overview after the replaced item changed meanwhile and shows that the proposal lapses', () => {
    const { fixture, element, changed, reloaded } = render(memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' }));
    const fresh = memoryOverview([memoryItem({ text: 'Edited text.' })], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Edited text.' })]);
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
    controller.expectOne('/api/memory').flush(fresh);
    fixture.detectChanges();

    expect(changed.length).toBe(0);
    expect(reloaded).toEqual([fresh]);
    expect(element.querySelector('.regista-memory-error')?.textContent).toContain('regista.memory.error.replaced-changed');
  });

  it.each([
    [{ code: 'ReplacedItemChanged' }, 409, 1],
    [{ code: 'MemoryFull' }, 409, 0],
    [{ code: 'NotAllowed' }, 409, 0],
    [{ code: 'Duplicate' }, 409, 0],
    [null, 500, 0],
  ])('emits lapsed only when the replaced item changed: %j with status %i emits %i', (body, status, expected) => {
    const { element, fixture } = render();
    let lapsed = 0;
    fixture.componentInstance.lapsed.subscribe(() => lapsed++);
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(body, { status, statusText: 'Error' });
    controller.match('/api/memory');
    expect(lapsed).toBe(expected);
  });

  it('emits started when a decision is sent', () => {
    const { element, fixture } = render();
    let started = 0;
    fixture.componentInstance.started.subscribe(() => started++);

    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    expect(started).toBe(1);
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
  });

  it('does not reload the overview after other refusals, but reports every other 409 as refused', () => {
    const { element, fixture } = render();
    let refused = 0;
    fixture.componentInstance.refused.subscribe(() => refused++);
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    TestBed.inject(HttpTestingController)
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    expect(refused).toBe(1);
  });

  it.each([
    [{ code: 'ReplacedItemChanged' }, 409],
    [null, 404],
    [null, 500],
  ])('does not report a refusal for %j with status %i', (body, status) => {
    const { element, fixture } = render();
    let refused = 0;
    fixture.componentInstance.refused.subscribe(() => refused++);
    (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(body, { status, statusText: 'Error' });
    controller.match('/api/memory');
    expect(refused).toBe(0);
  });

  it('asks the owner to write the text of an empty pasted-command card and hides Keep', () => {
    const { element } = render(memoryCandidate({ proposedText: '', origin: 'PastedByCommand' }));

    expect(element.querySelector('.regista-memory-write-yourself')?.textContent).toContain('regista.memory.write-yourself');
    expect(element.querySelector('.regista-memory-accept')).toBeNull();
    expect(element.querySelector('.regista-memory-change')).not.toBeNull();
  });

  it('offers only Delete for an expired candidate', () => {
    const { element } = render(memoryCandidate({ status: 'Expired' }));

    expect(element.querySelector('.regista-memory-delete')).not.toBeNull();
    expect(element.querySelector('.regista-memory-accept')).toBeNull();
    expect(element.querySelector('.regista-memory-change')).toBeNull();
    expect(element.querySelector('.regista-memory-reject')).toBeNull();
  });

  it('offers only Delete for a rejected candidate', () => {
    const { element } = render(memoryCandidate({ status: 'Rejected' }));
    (element.querySelector('.regista-memory-delete') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
    expect(element.querySelector('.regista-memory-accept')).toBeNull();
  });
});
