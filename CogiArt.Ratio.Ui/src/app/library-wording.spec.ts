// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What Ratio tells the library: where a security notice leads, and the readable names of the tools of the known apps. */
import { KC_OWNER_NOTICE_PLACES } from '@cogiart/common/auth';
import { KC_MCP_TOOL_NAME_KEYS } from '@cogiart/common/mcp-client';
import { appConfig } from './app.config';
import { OWNER_NOTICE_PLACES } from './domain/constants/owner-notice-places.constants';
import { TOOL_NAME_KEYS } from './domain/constants/tool-names.constants';

describe('library wording', () => {
  it('gives the library the places of its notices and the names of the known tools', () => {
    expect(appConfig.providers).toContainEqual({ provide: KC_OWNER_NOTICE_PLACES, useValue: OWNER_NOTICE_PLACES });
    expect(appConfig.providers).toContainEqual({ provide: KC_MCP_TOOL_NAME_KEYS, useValue: TOOL_NAME_KEYS });
  });

  it('leads a notice to the card of the connection on the settings page', () => {
    expect(OWNER_NOTICE_PLACES.linkSource).toEqual({ path: '/settings', queryParams: { section: 'app-link' } });
  });
});
