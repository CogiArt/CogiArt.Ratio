// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of an order page in Dictor as a link may use it, checked again because it comes over the wire: exactly an http or https
 * origin followed by /orders/ and a canonical lower-case id, without user, query or fragment. Anything else is null.
 * A browser link additionally needs a loopback host (isLoopbackAddress); the jump of the client shell takes only the order id
 * (dictorOrderId), so the host does not matter there.
 * @param value - The address of a draft note
 */
import { DICTOR_LOOPBACK_HOSTS, DICTOR_ORDER_PATH_PATTERN, LINK_DEFAULT_PORTS } from '../constants/run.constants';

export function dictorOrderUrl(value: string | null): string | null {
  if (value === null || !URL.canParse(value)) {
    return null;
  }

  const url = new URL(value);
  return url.protocol in LINK_DEFAULT_PORTS && DICTOR_ORDER_PATH_PATTERN.test(url.pathname) && value === url.origin + url.pathname
    ? value
    : null;
}

/** The order id of an address dictorOrderUrl accepts, else null. */
export function dictorOrderId(value: string | null): string | null {
  const accepted = dictorOrderUrl(value);
  return accepted === null ? null : accepted.slice(accepted.lastIndexOf('/') + 1);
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
