// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { MainPageComponent } from './main-page.component';

describe('MainPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MainPageComponent, TranslateModule.forRoot()] });
  });

  it('shows the empty chat with the S2 note and a disabled input', () => {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#regista-chat-pending')?.textContent).toContain('regista.chat.pending');
    expect((element.querySelector('#regista-chat-input') as HTMLTextAreaElement).disabled).toBe(true);
  });
});
