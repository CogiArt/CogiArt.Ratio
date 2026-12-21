// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { toSettingsSection } from './settings-section.helper';

describe('toSettingsSection', () => {
  it.each(['ai', 'mcp-client', 'speech'])('knows the section %s', (name) => {
    expect(toSettingsSection(name)).toBe(name);
  });

  it.each([null, undefined, '', 'unknown', 'toString', '__proto__'])('treats %s as no section', (name) => {
    expect(toSettingsSection(name)).toBeNull();
  });
});
