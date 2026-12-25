// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads which model the assistant answers with, from the LLM area of CogiArt.Common. Fails when the lists cannot be read.
 */
import { inject, Injectable } from '@angular/core';
import { DataLlmSettingsService } from '@cogiart/common/llm';
import { forkJoin, map, Observable } from 'rxjs';
import { assistantModelOf } from '../../domain/helpers/assistant-model.helper';
import { AssistantModel } from '../../domain/models/settings/assistant-model.interface';

@Injectable({ providedIn: 'root' })
export class AssistantModelService {
  private readonly api = inject(DataLlmSettingsService);

  read(): Observable<AssistantModel> {
    return forkJoin([this.api.tasks(), this.api.models()]).pipe(map(([tasks, models]) => assistantModelOf(tasks, models)));
  }
}
