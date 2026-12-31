// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of an entry's page in another app (an order of Dictor, a note of Auditus) as a link may use it, checked again because it
 * comes over the wire: exactly an http or https origin followed by the page's path and a canonical lower-case id, without user, query or
 * fragment. Anything else is null. A browser link additionally needs a loopback host (isLoopbackAddress); a jump takes only the id
 * (dictorOrderId, auditusNoteId), so the host does not matter there.
 * @param value - The address of a note
 */
import { AUDITUS_NOTE_PATH_PATTERN, DICTOR_LOOPBACK_HOSTS, DICTOR_ORDER_PATH_PATTERN, LINK_DEFAULT_PORTS } from '../constants/run.constants';

function pageUrl(value: string | null, path: RegExp): string | null {
  if (value === null || !URL.canParse(value)) {
    return null;
  }

  const url = new URL(value);
  return url.protocol in LINK_DEFAULT_PORTS && path.test(url.pathname) && value === url.origin + url.pathname ? value : null;
}

const lastSegment = (url: string | null): string | null => (url === null ? null : url.slice(url.lastIndexOf('/') + 1));

export function dictorOrderUrl(value: string | null): string | null {
  return pageUrl(value, DICTOR_ORDER_PATH_PATTERN);
}

/** The order id of an address dictorOrderUrl accepts, else null. */
export function dictorOrderId(value: string | null): string | null {
  return lastSegment(dictorOrderUrl(value));
}

export function auditusNoteUrl(value: string | null): string | null {
  return pageUrl(value, AUDITUS_NOTE_PATH_PATTERN);
}

/** The note id of an address auditusNoteUrl accepts, else null. */
export function auditusNoteId(value: string | null): string | null {
  return lastSegment(auditusNoteUrl(value));
}

/** Whether an address dictorOrderUrl accepted points at exactly 127.0.0.1, localhost or [::1]. */
export function isLoopbackAddress(value: string): boolean {
  return DICTOR_LOOPBACK_HOSTS.includes(new URL(value).hostname);
}

/** Host (ASCII form) and port of a link address as dictorOrderUrl accepted it, the port also when it is the default. */
export function linkAddress(value: string): string {
  const url = new URL(value);
  return `${url.hostname}:${url.port || LINK_DEFAULT_PORTS[url.protocol]}`;
}
