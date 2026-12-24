# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""The owner finds the installed Ratio connected to the installed Dictor of the same server and has a draft written (together.sh).

Usage: together.py <ratio-client.py> <ratio-url> <ratio-state> <dictor-client.py> <dictor-url> <dictor-state>
       together.py tools <ratio-client.py> <ratio-url> <ratio-state> [<tool the owner set to ask>]
The second form only checks which tools run without asking and which ask, in the one connection of the setup.
Both owners are already set up by their own rehearsal clients, whose saved sessions are used. ratio-connect made the connection and its
token; the owner sees both in the lists. The model of both apps is the stand-in of together_llm.py.
Three orders: Dictor without a model (not done, nothing stored), with one (one draft, nothing released), and with Ratio's token
revoked after the card appeared (refused, nothing stored).
"""

import importlib.util
import json
import sys
import time
import urllib.error
import urllib.request

LLM_ADDRESS = "https://llm.local/v1/"
MODEL = "rehearsal-model"
# The marker by which the stand-in knows the owner's order.
QUESTION = "REHEARSAL-ORDER: please write a short note."
RUN_SECONDS = 120
READING_TOOLS = ("get_writing_result", "list_drafts", "get_draft")
WRITING_TOOLS = ("create_draft", "revise_draft")
SETUP_POLICIES = {**dict.fromkeys(READING_TOOLS, "Allowed"), **dict.fromkeys(WRITING_TOOLS, "Confirm")}
# What the owner sets to "ask" at the end; connecting again must not set it back.
OWNERS_CHOICE = "list_drafts"


def owner(source, name, base, state_file):
    spec = importlib.util.spec_from_file_location(name, source)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    client = module.Client(base)
    client.jar.load(state_file + ".cookies", ignore_discard=True)
    return client


def send(client, app, method, path, body=None, expect=(200, 201, 204)):
    """A request with a method of its own, as the app's page sends it."""
    data = None if body is None else json.dumps(body).encode()
    headers = {"Accept": "application/json", f"X-{app}-Request": "1", "Origin": client.base}
    if data is not None:
        headers["Content-Type"] = "application/json"
    request = urllib.request.Request(client.base + path, data=data, headers=headers, method=method)
    try:
        with client.opener.open(request, timeout=60) as response:
            status, content = response.status, response.read()
    except urllib.error.HTTPError as error:
        status, content = error.code, error.read()
    if status not in expect:
        sys.exit(f"{method} {path}: status {status}, expected {expect}: {content[:400]!r}")
    return json.loads(content) if content else None


def use_stand_in(client, app, task):
    """Enters the stand-in as the app's provider and model and chooses it for the task."""
    send(client, app, "POST", "/api/llm/providers", {
        "providerId": "rehearsal", "providerName": "Rehearsal", "requiresApiKey": False, "baseUrl": LLM_ADDRESS,
        "isEnabled": True, "priority": 1})
    send(client, app, "POST", "/api/llm/models",
         {"modelId": MODEL, "modelName": "Rehearsal", "apiModelId": MODEL, "providerId": "rehearsal"})
    send(client, app, "PUT", f"/api/llm/tasks/{task}", {"modelId": MODEL})


def expect_tools(ratio, connection_id, owners_choice=None):
    """Exactly the known tools: the reading ones run without asking, the writing ones and the owner's choice ask."""
    tools = ratio.json(f"/api/mcp-client/connections/{connection_id}/tools")
    policies = {item["name"]: item["policy"] for item in tools}
    expected = {**SETUP_POLICIES, **({owners_choice: "Confirm"} if owners_choice else {})}
    if policies != expected:
        sys.exit(f"The tools are not as expected: {policies}, expected {expected}")
    asking = sorted(name for name, policy in policies.items() if policy == "Confirm")
    print(f"tools: {len(policies) - len(asking)} without asking, {len(asking)} on ask ({', '.join(asking)})")
    return tools


def set_to_ask(ratio, tools, name):
    """The owner's own decision for one tool."""
    tool = next(item for item in tools if item["name"] == name)
    send(ratio, "Ratio", "PUT", f"/api/mcp-client/tools/{tool['id']}/policy",
         {"policy": "Confirm", "fingerprint": tool["seenFingerprint"]})


def only_connection(ratio):
    connections = ratio.json("/api/mcp-client/connections")
    if len(connections) != 1:
        sys.exit(f"Expected the one connection of the setup: {connections}")
    return connections[0]


def settled(ratio, run):
    for _ in range(RUN_SECONDS * 2):
        if run["status"] != "Working":
            return run
        time.sleep(0.5)
        run = ratio.json(f"/api/runs/{run['id']}")
    sys.exit("The run did not end.")


def order(ratio, before_click=None):
    """The owner asks, gets the card of create_draft, allows it; answers the ended run."""
    run = settled(ratio, ratio.json("/api/runs", {"segments": [{"kind": "Speech", "text": QUESTION}]}))
    if [card["toolName"] for card in run["pending"]] != ["create_draft"]:
        sys.exit(f"No card of create_draft: {run}")
    if before_click:
        before_click()
    return settled(ratio, ratio.json(f"/api/runs/{run['id']}/confirmations/{run['pending'][0]['id']}", {"decision": "Approve"}))


def stored(dictor):
    """Dictor's orders and filed documents."""
    return ({item["id"] for item in dictor.json("/api/orders")}, len(dictor.json("/api/filings")))


def expect_not_done(ratio, dictor, kind, before_click=None):
    before = stored(dictor)
    run = order(ratio, before_click)
    if [notice["kind"] for notice in run["callNotices"]] != [kind]:
        sys.exit(f"Expected the notice {kind}: {run}")
    if stored(dictor) != before:
        sys.exit(f"Dictor stored something although {kind}.")
    print(f"not done, said so ({kind}), nothing stored")


def main():
    if sys.argv[1] == "tools":
        ratio = owner(sys.argv[2], "ratio_client", sys.argv[3], sys.argv[4])
        expect_tools(ratio, only_connection(ratio)["id"], sys.argv[5] if len(sys.argv) > 5 else None)
        return

    ratio = owner(sys.argv[1], "ratio_client", sys.argv[2], sys.argv[3])
    dictor = owner(sys.argv[4], "dictor_client", sys.argv[5], sys.argv[6])
    tokens = dictor.json("/api/mcp/tokens")
    if [(token["issuedFor"], token["scope"], token["state"]) for token in tokens] != [("ratio", "own-orders", "Active")]:
        sys.exit(f"Dictor does not show exactly the one token issued for Ratio: {tokens}")

    # On a server a plain http address is refused, also one of this machine.
    refused = ratio.call("/api/mcp-client/connections", {
        "key": "plain", "name": "Plain", "baseUrl": "http://127.0.0.1:1/mcp", "token": "rehearsal-value-of-no-app",
        "reachesOutside": False}, expect=(400,))
    if b"must start with https" not in refused:
        sys.exit(f"The plain address was refused for another reason: {refused[:400]!r}")
    connection = f"/api/mcp-client/connections/{only_connection(ratio)['id']}"
    ratio.call(f"{connection}/test", {}, expect=(200,))
    seen = ratio.json("/api/mcp-client/connections")[0]
    if (seen["key"], seen["baseUrl"], seen["madeBySetup"], seen["reachesOutside"]) != ("dictor", sys.argv[5] + "/mcp", True, True):
        sys.exit(f"The setup stored another connection: {seen}")
    if seen["lastStatus"] != "Ok" or seen["serverName"] != "cogiart-dictor" or seen["toolCounts"]["accepted"] != len(SETUP_POLICIES):
        sys.exit(f"Ratio did not reach Dictor: {seen['lastStatus']}, server {seen['serverName']}, tools {seen['toolCounts']}")
    print(f"connected: {seen['serverName']} {seen['serverVersion']}, {seen['toolCounts']['accepted']} tools accepted")
    tools = expect_tools(ratio, seen["id"])

    use_stand_in(ratio, "Ratio", "orchestration")
    expect_not_done(ratio, dictor, "JobNoModel")

    use_stand_in(dictor, "Dictor", "writing")
    orders, filings = stored(dictor)
    run = order(ratio)
    new_orders, new_filings = stored(dictor)
    added_orders = new_orders - orders
    if len(added_orders) != 1 or new_filings != filings:
        sys.exit(f"Expected one new draft and nothing released: {len(added_orders)} orders, {new_filings - filings} filings; {run}")
    order_id = added_orders.pop()
    if dictor.json(f"/api/orders/{order_id}")["currentRound"] != 1:
        sys.exit("The new order has not exactly one draft.")
    answers = [message["text"] for message in run["messages"] if message["role"] == "Assistant"]
    if run["status"] != "Answered" or run["callNotices"] or f"Order {order_id}" not in answers:
        sys.exit(f"Ratio did not report the end with the order: {run}")
    print("done: one draft in Dictor, nothing released, Ratio named the order")

    expect_not_done(ratio, dictor, "Refused",
                    before_click=lambda: send(dictor, "Dictor", "DELETE", f"/api/mcp/tokens/{tokens[0]['id']}"))
    set_to_ask(ratio, tools, OWNERS_CHOICE)
    expect_tools(ratio, seen["id"], OWNERS_CHOICE)


if __name__ == "__main__":
    main()
