// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the record of actions: how many calls it holds and how long one stays, and deleting it.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { MEMORY_PATH, RECORD_SEGMENT } from '../../domain/constants/memory.constants';
import { ActionRecord } from '../../domain/models/memory/action-record.interface';

@Injectable({ providedIn: 'root' })
export class ActionRecordService {
  private readonly http = inject(HttpClient);

  summary(): Observable<ActionRecord> {
    return this.http.get<ActionRecord>(`${MEMORY_PATH}/${RECORD_SEGMENT}`);
  }

  delete(): Observable<ActionRecord> {
    return this.http.delete<ActionRecord>(`${MEMORY_PATH}/${RECORD_SEGMENT}`);
  }
}
