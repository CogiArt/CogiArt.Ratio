// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads what is missing before the owner's next request (apps not connected or not reachable, no model). A failed read is null:
 * the page then says nothing rather than something that may not be true.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { kcBackgroundContext } from '@cogiart/common/core';
import { catchError, map, Observable, of } from 'rxjs';
import { READINESS_PATH } from '../../domain/constants/run.constants';
import { ConnectionNotice } from '../../domain/models/runs/connection-notice.interface';
import { Readiness } from '../../domain/models/runs/readiness.interface';

@Injectable({ providedIn: 'root' })
export class ReadinessService {
  private readonly http = inject(HttpClient);

  /** @param background - True for a read nobody asked for: it never keeps a session alive */
  read(background = false): Observable<ConnectionNotice[] | null> {
    return this.http.get<Readiness | null>(READINESS_PATH, { context: kcBackgroundContext(background) }).pipe(
      map((readiness) => readiness?.notices ?? null),
      catchError(() => of(null)),
    );
  }
}
