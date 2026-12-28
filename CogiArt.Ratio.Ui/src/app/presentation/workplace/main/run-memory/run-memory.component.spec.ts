// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The remembered line under a run says for each project or decision why it applied: by a word or by its meaning.
 */
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { EMPTY_RUN_MEMORY } from '../../../../domain/constants/memory.constants';
import { activeItem } from '../../../../testing/memory-fixtures.testing';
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
