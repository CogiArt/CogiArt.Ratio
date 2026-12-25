// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmModel, LlmTask } from '@cogiart/common/llm';
import { assistantModelOf } from './assistant-model.helper';

const task = (over: Partial<LlmTask>): LlmTask => ({ taskKey: 'orchestration', effectiveModelId: null, effectiveModelName: null, ...over }) as LlmTask;

describe('assistantModelOf', () => {
  it('is missing while the assistant task has no usable model', () => {
    expect(assistantModelOf([task({})], [])).toEqual({ configured: false, modelName: null });
    expect(assistantModelOf([task({ taskKey: 'summary', effectiveModelId: 'x' })], [])).toEqual({ configured: false, modelName: null });
  });

  it('names the model that answers', () => {
    expect(assistantModelOf([task({ effectiveModelId: 'm', effectiveModelName: 'Example model' })], [])).toEqual({
      configured: true,
      modelName: 'Example model',
    });
  });

  it('falls back to the address name of the model', () => {
    const models = [{ modelId: 'm', apiModelId: 'example-1' } as LlmModel];

    expect(assistantModelOf([task({ effectiveModelId: 'm' })], models).modelName).toBe('example-1');
  });
});
