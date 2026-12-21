// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Maps the failure of a run request to the i18n key the pages show: a conflict (another request is still worked on), a bad request (the
 * message is empty or too long), a missing run, or anything else. Shared by the main page and the bar page so both say the same.
 * @param error - The error the HTTP call raised
 */
import { HttpErrorResponse } from '@angular/common/http';
import {
  ERROR_BUSY_KEY,
  ERROR_FAILED_KEY,
  ERROR_MESSAGE_INVALID_KEY,
  ERROR_NOT_FOUND_KEY,
  HTTP_BAD_REQUEST,
  HTTP_CONFLICT,
  HTTP_NOT_FOUND,
} from '../../domain/constants/run.constants';

export function runErrorKey(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  if (status === HTTP_CONFLICT) {
    return ERROR_BUSY_KEY;
  }

  if (status === HTTP_BAD_REQUEST) {
    return ERROR_MESSAGE_INVALID_KEY;
  }

  return status === HTTP_NOT_FOUND ? ERROR_NOT_FOUND_KEY : ERROR_FAILED_KEY;
}
