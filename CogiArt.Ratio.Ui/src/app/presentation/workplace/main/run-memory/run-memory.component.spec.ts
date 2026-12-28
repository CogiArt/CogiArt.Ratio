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
  it('mentions the memory use only when a project or decision may have gone along', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const shown = (...kinds: ('Preference' | 'Rule' | 'Project')[]) => {
      fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: kinds.map((kind, index) => activeItem({ id: `${index}`, kind })) });
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector('.ratio-run-memory-active') !== null;
    };

    expect(shown('Preference', 'Rule')).toBe(false);
    expect(shown('Preference', 'Project')).toBe(true);
  });

  it('counts a fact about the owner as memory use and points to About me under its suggestion', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: [activeItem({ isFact: true })], offered: [memoryCandidate({ isFact: true })] });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.ratio-run-memory-active')).not.toBeNull();
    expect(element.querySelector('.ratio-run-memory-active .ratio-memory-kind')?.textContent).toContain('ratio.memory.kind.owner-fact');
    expect(element.querySelector('.ratio-run-memory-about-me')?.textContent).toContain('ratio.memory.about-me-hint');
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
