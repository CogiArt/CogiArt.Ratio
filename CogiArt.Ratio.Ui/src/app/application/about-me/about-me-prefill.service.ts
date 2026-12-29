// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP call for what a conversation suggests for «About me»: a POST, because it may cost a call of the AI model. The answer is handed on, never kept.
 * @param id - The conversation
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import type { KcAboutMeSuggestion } from '@cogiart/common/frame/outside';
import { Observable } from 'rxjs';
import { ABOUT_ME_PAGE } from '../../domain/constants/about-me.constants';
import { CONVERSATIONS_PATH } from '../../domain/constants/conversation.constants';

@Injectable({ providedIn: 'root' })
export class AboutMePrefillService {
  private readonly http = inject(HttpClient);

  read(id: string): Observable<KcAboutMeSuggestion> {
    const url = `${CONVERSATIONS_PATH}/${encodeURIComponent(id)}/${ABOUT_ME_PAGE}`;
    return this.http.post<KcAboutMeSuggestion>(url, {});
  }
}
