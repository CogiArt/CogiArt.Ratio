// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The remembered line under a run says for each project or decision why it applied: by a word or by its meaning.
 */
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { EMPTY_RUN_MEMORY } from '../../../../domain/constants/memory.constants';
import { activeItem, memoryCandidate } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { RunMemoryComponent } from './run-memory.component';

describe('RunMemoryComponent', () => {
  it('mentions the memory use only for what a keyword chose, not for what only went along', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const shown = (...kinds: ('Preference' | 'Rule' | 'Project')[]) => {
      fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: kinds.map((kind, index) => activeItem({ id: `${index}`, kind, matchedKeywords: kind === 'Project' ? ['Atlas'] : [] })) });
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector('.ratio-run-memory-active') !== null;
    };

    expect(shown('Preference', 'Rule')).toBe(false);
    expect(shown('Preference', 'Project')).toBe(true);
  });

  it('points to About me under a suggested fact about the owner', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [memoryCandidate({ isFact: true })] });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.ratio-run-memory-about-me')?.textContent).toContain('ratio.memory.about-me-hint');
  });

  it('counts only what a keyword or the meaning chose as used, and shows no line without one', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const sentAlong = [activeItem({ id: 'rule', kind: 'Rule' }), activeItem({ id: 'along', kind: 'Project' }), activeItem({ id: 'fact', isFact: true })];
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: sentAlong });
    fixture.detectChanges();
    expect(element.querySelector('.ratio-run-memory-active')).toBeNull();

    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: [...sentAlong, activeItem({ id: 'word', kind: 'Project', matchedKeywords: ['Atlas'] })] });
    fixture.detectChanges();
    expect(element.querySelectorAll('.ratio-run-memory-active li').length).toBe(1);
  });

  it('names the word or the meaning that chose an item', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    fixture.componentRef.setInput('memory', {
      ...EMPTY_RUN_MEMORY,
      activeItems: [
        activeItem({ id: 'word', kind: 'Project', matchedKeywords: ['Atlas'] }),
        activeItem({ id: 'meaning', kind: 'Decision', byMeaning: true }),
      ],
    });

    fixture.detectChanges();
    await fixture.whenStable();

    const lines = [...(fixture.nativeElement as HTMLElement).querySelectorAll('li')].map((line) => line.textContent ?? '');
    expect(lines[0]).toContain('ratio.memory.keywords.matched Atlas');
    expect(lines[0]).not.toContain('ratio.memory.found-by-meaning');
    expect(lines[1]).toContain('ratio.memory.found-by-meaning');
  });
});
