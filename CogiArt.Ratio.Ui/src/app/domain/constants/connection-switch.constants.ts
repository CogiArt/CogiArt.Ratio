// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The routes below the API base that only switch a connection, or one of its tools, off.
 * @param connectionId - The id of a connection
 * @param toolId - The id of a tool
 */
export const connectionOffRoute = (connectionId: string): string => `/connections/${encodeURIComponent(connectionId)}/switch-off`;
export const toolOffRoute = (toolId: string): string => `/connections/tools/${encodeURIComponent(toolId)}/switch-off`;
