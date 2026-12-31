// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a failed memory request: the server's problem code (text invalid, memory full, not allowed, duplicate, replaced item changed, keywords invalid), not found on
 * 404, an entry that reads differently by now, otherwise a general failure.
 * isRefusal tells whether the request was refused with HTTP 409, isMissing whether what it named is not there (404). memoryCardErrorKey is the text for a card: on the memory page a full memory
 * gets the text without the pointer to that page.
 * @param error - What the request failed with
 * @param onPage - True when the card stands on the memory page
 */
import { HttpErrorResponse } from '@angular/common/http';
import { MEMORY_ERROR_CHANGED_KEY, MEMORY_ERROR_FAILED_KEY, MEMORY_ERROR_FULL_ON_PAGE_KEY, MEMORY_ERROR_KEYS, MEMORY_ERROR_NOT_FOUND_KEY, MEMORY_HTTP_CONFLICT, MEMORY_HTTP_NOT_FOUND, MemoryProblemCode, PROBLEM_CODE_FIELD } from '../../domain/constants/memory.constants';
import { MemoryItemChangedError } from './memory-item-changed.error';

export function isRefusal(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === MEMORY_HTTP_CONFLICT;
}

export function isMissing(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === MEMORY_HTTP_NOT_FOUND;
}

export function memoryErrorKey(error: unknown): string {
  if (error instanceof MemoryItemChangedError) {
    return MEMORY_ERROR_CHANGED_KEY;
  }

  if (!(error instanceof HttpErrorResponse)) {
    return MEMORY_ERROR_FAILED_KEY;
  }

  if (error.status === MEMORY_HTTP_NOT_FOUND) {
    return MEMORY_ERROR_NOT_FOUND_KEY;
  }

  const body: unknown = error.error;
  const code = typeof body === 'object' && body !== null ? (body as Record<string, unknown>)[PROBLEM_CODE_FIELD] : null;
  return typeof code === 'string' && Object.hasOwn(MEMORY_ERROR_KEYS, code) ? MEMORY_ERROR_KEYS[code as MemoryProblemCode] : MEMORY_ERROR_FAILED_KEY;
}

export function memoryCardErrorKey(error: unknown, onPage: boolean): string {
  const key = memoryErrorKey(error);
  return key === MEMORY_ERROR_KEYS.MemoryFull && onPage ? MEMORY_ERROR_FULL_ON_PAGE_KEY : key;
}
