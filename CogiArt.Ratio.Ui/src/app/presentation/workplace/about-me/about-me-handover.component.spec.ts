// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { of, Subject } from 'rxjs';
import { AboutMeClickService } from '../../../application/about-me/about-me-click.service';
import { AboutMeHandoverComponent } from './about-me-handover.component';

const ID = '11111111-1111-1111-1111-111111111111';
const URL = '/api/conversations/' + ID + '/about-me';

describe('the handover page of About me', () => {
  function render(framed: boolean, accepted = true, clicked = of(false)) {
    const suggestAboutMe = vi.fn(() => accepted);
    TestBed.configureTestingModule({
      imports: [AboutMeHandoverComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AboutMeClickService, useValue: { take: () => clicked } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: new Map([['conversationId', ID]]) } } },
        { provide: KC_FRAME_OUTSIDE, useValue: framed ? { suggestAboutMe } : null },
      ],
    });
    const back = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(AboutMeHandoverComponent);
    fixture.detectChanges();
    return { fixture, suggestAboutMe, back, http: TestBed.inject(HttpTestingController) };
  }

  it('hands the pre-fill to the frame', () => {
    const { suggestAboutMe, http } = render(true);
    const request = http.expectOne(URL);
    expect(request.request.method).toBe('POST');
    request.flush({ callName: 'Mira' });
    expect(suggestAboutMe).toHaveBeenCalledWith({ callName: 'Mira' });
  });

  it('marks the values to be saved after the click, and only then', () => {
    const clicked = new Subject<boolean>();
    const { suggestAboutMe, http } = render(true, true, clicked);
    http.expectOne(URL).flush({ callName: 'Mira' });
    expect(suggestAboutMe).not.toHaveBeenCalled();
    clicked.next(true);
    clicked.complete();
    expect(suggestAboutMe).toHaveBeenCalledExactlyOnceWith({ callName: 'Mira', save: true });
  });

  it('says that it loads while it reads, and gives the read up when the owner leaves', () => {
    const { fixture, http } = render(true);
    const request = http.expectOne(URL);
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="status"]')?.textContent).toContain('ratio.bar.loading');
    fixture.destroy();
    expect(request.cancelled).toBe(true);
  });

  it('goes back into the conversation when the frame does not take it', () => {
    const { back, http } = render(true, false);
    http.expectOne(URL).flush({ callName: 'Mira' });
    expect(back).toHaveBeenCalledWith('/ratio?conversation=' + ID, { replaceUrl: true });
  });

  it('stays for the frame to move on when it takes it', () => {
    const { back, http } = render(true);
    http.expectOne(URL).flush({ callName: 'Mira' });
    expect(back).not.toHaveBeenCalled();
  });

  it('hands on that a conversation is gone', () => {
    const { suggestAboutMe, http } = render(true);
    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });
    expect(suggestAboutMe).toHaveBeenCalledWith({ gone: true });
  });

  it('leads back after another failure and hands on nothing', () => {
    const { suggestAboutMe, back, http } = render(true);
    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    expect(suggestAboutMe).not.toHaveBeenCalled();
    expect(back).toHaveBeenCalled();
  });

  it('reads nothing without a frame', () => {
    const { back, http } = render(false);
    http.expectNone(URL);
    expect(back).toHaveBeenCalled();
  });
});
