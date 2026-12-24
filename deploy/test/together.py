# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""The owner connects the installed Ratio to the installed Dictor of the same server (together.sh).

Usage: together.py <ratio-client.py> <ratio-url> <ratio-state> <dictor-client.py> <dictor-url> <dictor-state>
Both owners are already set up by their own rehearsal clients, whose saved sessions are used. The token of the connection passes from
one app to the other inside this process only and is never printed.
"""

import importlib.util
import sys


def owner(source, name, base, state_file):
    spec = importlib.util.spec_from_file_location(name, source)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    client = module.Client(base)
    client.jar.load(state_file + ".cookies", ignore_discard=True)
    return client


def main():
    ratio = owner(sys.argv[1], "ratio_client", sys.argv[2], sys.argv[3])
    dictor = owner(sys.argv[4], "dictor_client", sys.argv[5], sys.argv[6])
    token = dictor.json("/api/mcp/tokens", {"label": "Ratio", "scope": "own-orders"}, expect=(201,))["token"]

    def connection(key, address):
        return {"key": key, "name": "Dictor", "baseUrl": address, "token": token, "reachesOutside": False}

    # On a server a plain http address is refused, also one of this machine.
    refused = ratio.call("/api/mcp-client/connections", connection("plain", "http://127.0.0.1:1/mcp"), expect=(400,))
    if b"must start with https" not in refused:
        sys.exit(f"The plain address was refused for another reason: {refused[:400]!r}")
    ratio.call("/api/mcp-client/connections", connection("dictor", sys.argv[5] + "/mcp"), expect=(200, 201))
    added = ratio.json("/api/mcp-client/connections")
    ratio.call(f"/api/mcp-client/connections/{added[0]['id']}/test", {}, expect=(200,))
    seen = ratio.json("/api/mcp-client/connections")[0]
    if seen["lastStatus"] != "Ok" or seen["serverName"] != "cogiart-dictor" or seen["toolCounts"]["new"] != 5:
        sys.exit(f"Ratio did not reach Dictor: {seen['lastStatus']}, server {seen['serverName']}")
    print(f"connected: {seen['serverName']} {seen['serverVersion']}, {seen['toolCounts']['new']} new tools")


if __name__ == "__main__":
    main()
