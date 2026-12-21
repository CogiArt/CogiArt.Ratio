// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NoAutofillDirective } from './no-autofill.directive';

@Component({
  selector: 'ratio-no-autofill-host',
  imports: [NoAutofillDirective],
  template: '<input id="marked" type="password" ratioNoAutofill /><input id="plain" type="password" />',
})
class HostComponent {}

describe('NoAutofillDirective', () => {
  const render = (): HTMLElement => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('sets the opt-outs of the browser and the common password managers on the marked input', () => {
    const marked = render().querySelector('#marked') as HTMLInputElement;
    expect(marked.getAttribute('autocomplete')).toBe('new-password');
    expect(marked.hasAttribute('data-1p-ignore')).toBe(true);
    expect(marked.getAttribute('data-lpignore')).toBe('true');
    expect(marked.hasAttribute('data-bwignore')).toBe(true);
    expect(marked.getAttribute('data-form-type')).toBe('other');
  });

  it('leaves an input without the directive alone', () => {
    const plain = render().querySelector('#plain') as HTMLInputElement;
    expect(plain.hasAttribute('autocomplete')).toBe(false);
    expect(plain.hasAttribute('data-1p-ignore')).toBe(false);
  });
});
