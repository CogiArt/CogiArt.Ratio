// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps password managers from offering to fill or store a secret input of Ratio that is not the Ratio sign-in: a key or a token of another
 * service. It sets autocomplete="new-password" (the built-in manager of Chrome and Edge ignores "off" on a password field) and the opt-outs
 * the common managers read (1Password data-1p-ignore, LastPass data-lpignore, Bitwarden data-bwignore, the generic data-form-type).
 * The sign-in and setup cards of CogiArt.Common handle their own fields and do not use it: `<input type="password" ratioNoAutofill />`.
 */
import { Directive } from '@angular/core';

@Directive({
  selector: 'input[ratioNoAutofill]',
  host: {
    autocomplete: 'new-password',
    'data-1p-ignore': '',
    'data-lpignore': 'true',
    'data-bwignore': '',
    'data-form-type': 'other',
  },
})
export class NoAutofillDirective {}
