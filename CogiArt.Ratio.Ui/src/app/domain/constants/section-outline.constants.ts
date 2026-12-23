// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where input lives that a jump from the client shell would destroy. UNSAVED_MARKER_SELECTOR matches whenever one of these elements
 * exists: an editor of the memory page, an open dialog, recovery codes or an authenticator secret shown once, the password form asked
 * for again, an open panel or field of the connections card, a tool policy that can be saved or is being saved, and a button that is
 * disabled because its answer is still on the way. TYPED_FIELD_SELECTOR matches the fields of the settings and the profile that are
 * lost when they hold text
 * (search fields, switches, sliders and selects are not among them: they filter or are saved at once).
 */
export const UNSAVED_MARKER_SELECTOR = [
  'ratio-memory-page textarea',
  'ngb-modal-window',
  'kc-recovery-codes',
  '#kc-totp-secret',
  'kc-step-up-form',
  'kc-mcp-client-add-panel',
  'kc-mcp-client-credentials-form',
  'kc-mcp-client-connections-card .rename-input',
  'kc-mcp-client-tools-panel .tool-save:not(:disabled)',
  'kc-mcp-client-tools-panel .tool-policy:disabled',
  '#kc-totp-renew:disabled',
  '#kc-totp-confirm:disabled',
  '#kc-app-link-connect:disabled',
].join(', ');

const TEXT_INPUT = 'input:not([type=search], [type=checkbox], [type=radio], [type=range])';

export const TYPED_FIELD_SELECTOR = ['ratio-settings-page', 'ratio-profile-page']
  .flatMap((page) => [`${page} ${TEXT_INPUT}`, `${page} textarea`])
  .join(', ');
