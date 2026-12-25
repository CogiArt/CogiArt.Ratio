// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Finds the model of the assistant from the lists of the LLM area: the effective model of the task "orchestration" (the API already
 * applies the default model and leaves out a model that cannot answer) and its name.
 * @param tasks - The declared tasks with their effective models
 * @param models - The stored models
 */
import { LlmModel, LlmTask } from '@cogiart/common/llm';
import { ASSISTANT_TASK_KEY } from '../constants/llm-tasks.constants';
import { AssistantModel } from '../models/settings/assistant-model.interface';

const NO_MODEL: AssistantModel = { configured: false, modelName: null };

export function assistantModelOf(tasks: readonly LlmTask[], models: readonly LlmModel[]): AssistantModel {
  const task = tasks.find((candidate) => candidate.taskKey === ASSISTANT_TASK_KEY);
  if (!task?.effectiveModelId) return NO_MODEL;
  const model = models.find((candidate) => candidate.modelId === task.effectiveModelId);
  return { configured: true, modelName: task.effectiveModelName ?? model?.apiModelId ?? null };
}
