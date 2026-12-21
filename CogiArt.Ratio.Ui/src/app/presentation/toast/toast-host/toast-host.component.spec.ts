// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@cogiart/common/auth';
import { TranslateModule } from '@ngx-translate/core';
import { ToastService } from '../toast.service';
import { ToastHostComponent } from './toast-host.component';

describe('ToastHostComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [ToastHostComponent, TranslateModule.forRoot()],
      providers: [{ provide: SessionStateService, useValue: { state: signal({ state: 'SignedIn' }) } }],
    });
    const fixture = TestBed.createComponent(ToastHostComponent);
    fixture.detectChanges();
    return { fixture, service: TestBed.inject(ToastService), host: fixture.nativeElement as HTMLElement };
  };

  const toastElements = (host: HTMLElement): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('ngb-toast'));

  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('renders no toast while the stack is empty', () => {
    const { host } = create();
    expect(toastElements(host).length).toBe(0);
  });

  it('shows a success toast as a polite status region', () => {
    const { fixture, service, host } = create();
    service.showSuccess('Gespeichert.');
    fixture.detectChanges();
    const [toast] = toastElements(host);
    expect(toastElements(host).length).toBe(1);
    expect(toast.textContent).toContain('Gespeichert.');
    expect(toast.getAttribute('role')).toBe('status');
    expect(toast.getAttribute('aria-live')).toBe('polite');
  });

  it('shows an error toast as an assertive alert', () => {
    const { fixture, service, host } = create();
    service.showError('Fehler.');
    fixture.detectChanges();
    const [toast] = toastElements(host);
    expect(toast.getAttribute('role')).toBe('alert');
    expect(toast.getAttribute('aria-live')).toBe('assertive');
  });

  it('renders every toast as an ng-bootstrap toast with the toast classes of its kind', () => {
    const { fixture, service, host } = create();
    service.showSuccess('Gut');
    service.showError('Schlecht');
    fixture.detectChanges();
    const [success, error] = toastElements(host);
    expect(success.classList.contains('toast')).toBe(true);
    expect(success.classList.contains('ratio-toast-error')).toBe(false);
    expect(error.classList.contains('toast')).toBe(true);
    expect(error.classList.contains('ratio-toast-error')).toBe(true);
  });

  it('stacks several toasts in order', () => {
    const { fixture, service, host } = create();
    service.showSuccess('Erstes');
    service.showError('Zweites');
    fixture.detectChanges();
    expect(toastElements(host).map((toast) => toast.textContent)).toEqual([expect.stringContaining('Erstes'), expect.stringContaining('Zweites')]);
  });

  it('removes a toast with its close button, which carries a label', () => {
    const { fixture, service, host } = create();
    service.showSuccess('Weg');
    fixture.detectChanges();
    const button = host.querySelector<HTMLButtonElement>('ngb-toast button.toast-close')!;
    expect(button.getAttribute('aria-label')).toBe('common.close');
    button.click();
    fixture.detectChanges();
    expect(toastElements(host).length).toBe(0);
  });

  it('removes a toast by itself after its dismiss time', () => {
    const { fixture, service, host } = create();
    service.showSuccess('Kurz');
    fixture.detectChanges();
    vi.advanceTimersByTime(60_000);
    fixture.detectChanges();
    expect(toastElements(host).length).toBe(0);
  });

  it('binds the text as text, never as markup', () => {
    const { fixture, service, host } = create();
    service.showError('<img src=x onerror="alert(1)"><b>fett</b>');
    fixture.detectChanges();
    expect(host.querySelector('img')).toBeNull();
    expect(host.querySelector('b')).toBeNull();
    expect(toastElements(host)[0].textContent).toContain('<b>fett</b>');
  });
});
