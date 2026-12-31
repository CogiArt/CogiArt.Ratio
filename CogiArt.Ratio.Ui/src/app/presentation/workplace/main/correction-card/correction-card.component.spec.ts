// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The question after a changed draft: the owner's own words with the kind of text in front, what is sent for each answer, a rule offered
 * for change only when there is one, a refusal that keeps the text, and an edited text that was pasted.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { CorrectionQuestion } from '../../../../domain/models/memory/correction-question.interface';
import { MemoryItem } from '../../../../domain/models/memory/memory-item.interface';
import { inputEvent } from '../../../../testing/input-events.testing';
import { anchoredItem, ITEM_ID, memoryItem, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { typeInto } from '../../../../testing/typing.testing';
import { CorrectionCardComponent } from './correction-card.component';

const RUN_ID = '55555555-5555-5555-5555-555555555555';
const URL = `/api/memory/corrections/${RUN_ID}`;
const WORDS = 'Ohne Gruss am Schluss.';

describe('CorrectionCardComponent', () => {
  let fixture: ComponentFixture<CorrectionCardComponent>;
  let http: HttpTestingController;
  let kept: string[];
  let declined: number;

  const element = () => fixture.nativeElement as HTMLElement;
  const field = () => element().querySelector('.ratio-correction-text') as HTMLTextAreaElement;
  const fieldLabel = () => field().labels?.[0]?.textContent?.trim();
  const button = (name: string) => element().querySelector<HTMLButtonElement>(`.ratio-correction-${name}`);
  const click = (name: string) => {
    button(name)?.click();
    fixture.detectChanges();
  };
  const type = (value: string) => {
    typeInto(field(), value);
    fixture.detectChanges();
  };

  async function open(items: MemoryItem[] = [], question: CorrectionQuestion = { words: WORDS, template: 'Offer' }): Promise<void> {
    await TestBed.configureTestingModule({ imports: [CorrectionCardComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    TestBed.inject(TranslateService).setTranslation('de', { 'ratio.correction.for-offer': 'Offerte: {{text}}' });
    TestBed.inject(TranslateService).use('de');
    fixture = TestBed.createComponent(CorrectionCardComponent);
    http = TestBed.inject(HttpTestingController);
    kept = [];
    declined = 0;
    fixture.componentInstance.kept.subscribe((text) => kept.push(text));
    fixture.componentInstance.declined.subscribe(() => declined++);
    fixture.componentRef.setInput('question', question);
    fixture.componentRef.setInput('runId', RUN_ID);
    fixture.detectChanges();
    http.expectOne('/api/memory').flush(memoryOverview(items));
    fixture.detectChanges();
  }

  afterEach(() => http.verify());

  it('puts the kind of text in front of the words and stores what stands there', async () => {
    await open();
    expect(field().value).toBe(`Offerte: ${WORDS}`);

    click('yes');
    const sent = http.expectOne(URL);
    expect(sent.request.body).toEqual({ answer: 'Remember', text: `Offerte: ${WORDS}`, textKind: 'Speech' });
    sent.flush(memoryOverview());

    expect(kept).toEqual([`Offerte: ${WORDS}`]);
  });

  it('shows the words alone when the kind of text is not known', async () => {
    await open([], { words: WORDS, template: null });

    expect(field().value).toBe(WORDS);
  });

  it('keeps what the owner wrote when the same question is read again', async () => {
    await open();
    type('Kein Gruss.');
    fixture.componentRef.setInput('question', { words: WORDS, template: 'Offer' });
    fixture.detectChanges();

    expect(field().value).toBe('Kein Gruss.');
  });

  it('says that a text with a pasted part was pasted', async () => {
    await open();
    field().value = 'Eingefügt.';
    field().dispatchEvent(inputEvent('insertFromPaste'));
    fixture.detectChanges();

    click('yes');
    const sent = http.expectOne(URL);
    expect(sent.request.body).toEqual({ answer: 'Remember', text: 'Eingefügt.', textKind: 'Pasted' });
    sent.flush(memoryOverview());
  });

  it('offers no rule to change when only a project, a fact or a withdrawn rule is there', async () => {
    await open([anchoredItem(), memoryItem({ id: 'fact', isFact: true }), memoryItem({ id: 'gone', status: 'Withdrawn' })]);

    expect(button('change')).toBeNull();
  });

  it('changes a rule only when its text is another, and Escape goes back to the words', async () => {
    await open([memoryItem()]);
    expect(fieldLabel()).toBe('ratio.memory.edit-label');
    click('change');
    expect(field().value).toBe('Address customers formally.');
    expect(fieldLabel()).toBe('ratio.memory.version');
    expect(element().querySelector('.ratio-correction-words')?.textContent).toBe(WORDS);
    expect(button('save')?.disabled).toBe(true);

    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(field().value).toBe(`Offerte: ${WORDS}`);

    click('change');
    type('Address customers by name.');
    click('save');
    const sent = http.expectOne(URL);
    expect(sent.request.body).toMatchObject({ answer: 'ChangeRule', itemId: ITEM_ID, text: 'Address customers by name.', textKind: 'Speech' });
    sent.flush(memoryOverview());
    expect(kept).toEqual(['Address customers by name.']);
  });

  it('leaves a rule that is gone meanwhile and keeps what the owner wrote', async () => {
    await open([memoryItem()]);
    click('change');
    type('Address customers by name.');
    click('save');
    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne('/api/memory').flush(memoryOverview());
    fixture.detectChanges();

    expect(element().querySelector('.ratio-correction-rule')).toBeNull();
    expect(button('change')).toBeNull();
    expect(field().value).toBe('Address customers by name.');
    expect(element().querySelector('.ratio-correction-error')).not.toBeNull();
  });

  it('names what each button is about', async () => {
    await open([memoryItem()]);

    for (const name of ['yes', 'change', 'once']) {
      expect(button(name)?.getAttribute('aria-label')).toBe('ratio.memory.action-for');
    }
  });

  it('stores nothing for only this time', async () => {
    await open();

    click('once');
    const sent = http.expectOne(URL);
    expect(sent.request.body).toEqual({ answer: 'OnlyThisTime' });
    sent.flush(memoryOverview());

    expect(declined).toBe(1);
    expect(kept).toEqual([]);
  });

  it('says why a rule was refused and keeps the text', async () => {
    await open();

    click('yes');
    http.expectOne(URL).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element().querySelector('.ratio-correction-error')?.textContent).toContain('ratio.memory.error.full');
    expect(field().value).toBe(`Offerte: ${WORDS}`);
    expect(kept).toEqual([]);
  });
});
