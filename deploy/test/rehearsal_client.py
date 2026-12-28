# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""The owner of the rehearsal (rehearsal.sh): talks to the installed Ratio through the proxy, as a browser would.

Usage: rehearsal_client.py <step> <base-url> <state-file> [setup-link]
Throwaway CI machine only: the state file keeps the password and the authenticator secret of an owner that exists nowhere else.
"""

import base64
import hashlib
import hmac
import http.cookiejar
import importlib.util
import json
import os
import secrets
import ssl
import struct
import sys
import time
import urllib.error
import urllib.request

STEP_SECONDS = 30
DIGITS = 6
TIMEOUT_SECONDS = 60
# MemoryMeaningLimits.OfferMaxItems of Ratio
OFFERED_ITEMS = 10


class Client:
    def __init__(self, base):
        self.base = base
        context = ssl.create_default_context()
        # The proxy of the rehearsal signs the certificate of the test name itself.
        context.check_hostname = False
        context.verify_mode = ssl.CERT_NONE
        self.jar = http.cookiejar.LWPCookieJar()
        self.opener = urllib.request.build_opener(
            urllib.request.HTTPSHandler(context=context), urllib.request.HTTPCookieProcessor(self.jar))

    def call(self, path, body=None, expect=(200,)):
        data = None if body is None else json.dumps(body).encode()
        headers = {"Accept": "application/json"}
        if data is not None:
            headers.update({"Content-Type": "application/json", "X-Ratio-Request": "1", "Origin": self.base})
        request = urllib.request.Request(self.base + path, data=data, headers=headers)
        try:
            with self.opener.open(request, timeout=TIMEOUT_SECONDS) as response:
                status, content = response.status, response.read()
        except urllib.error.HTTPError as error:
            status, content = error.code, error.read()
        if status not in expect:
            sys.exit(f"{path}: status {status}, expected {expect}: {content[:400]!r}")
        return content

    def json(self, path, body=None, expect=(200,)):
        return json.loads(self.call(path, body, expect))


def code(secret, state):
    """The next authenticator code that was not used yet: Ratio takes every time step only once."""
    while int(time.time()) // STEP_SECONDS <= state.get("step", 0):
        time.sleep(1)
    step = int(time.time()) // STEP_SECONDS
    state["step"] = step
    key = base64.b32decode(secret + "=" * (-len(secret) % 8))
    digest = hmac.new(key, struct.pack(">Q", step), hashlib.sha1).digest()
    offset = digest[-1] & 0x0F
    value = struct.unpack(">I", digest[offset:offset + 4])[0] & 0x7FFFFFFF
    return str(value % 10 ** DIGITS).zfill(DIGITS)


def check_signed_in(client):
    """The owner's session opens the areas behind the sign-in: the model providers and the connections to other apps."""
    client.call("/api/llm/providers")
    client.call("/api/mcp-client/connections")


def check_memory(client, state):
    """What Ratio remembered is still there, word for word."""
    if "memory" in state:
        texts = [item["text"] for item in client.json("/api/memory")["items"]]
        if texts != [state["memory"]]:
            sys.exit(f"The memory changed: {texts}")


def stand_in(client):
    """Enters the stand-in of together_llm.py as Ratio's model for its runs, the way together.py does it."""
    spec = importlib.util.spec_from_file_location("together", os.path.join(os.path.dirname(os.path.abspath(__file__)), "together.py"))
    together = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(together)
    together.use_stand_in(client, "Ratio", "orchestration")


def found_in_run(client, question, sentence):
    """Asks and answers the keywords by which the run took the remembered sentence, or None when the run did not take it."""
    run = client.json("/api/runs", {"segments": [{"kind": "Speech", "text": question}]})
    for _ in range(TIMEOUT_SECONDS * 2):
        if run["status"] != "Working":
            break
        time.sleep(0.5)
        run = client.json(f"/api/runs/{run['id']}")
    items = run["memory"]["activeItems"]
    return next((item["matchedKeywords"] for item in items if item["text"] == sentence), None)


def answered(client, question, continued=None):
    """A question, answered: in a conversation of its own, or following the run that "continued" names."""
    started = time.monotonic()
    body = {"segments": [{"kind": "Speech", "text": question}]}
    if continued is not None:
        body["continueRunId"] = continued
    run = client.json("/api/runs", body)
    for _ in range(TIMEOUT_SECONDS * 2):
        if run["status"] != "Working":
            break
        time.sleep(0.5)
        run = client.json(f"/api/runs/{run['id']}")
    memory = run["memory"]
    if run["status"] != "Answered" or memory["state"] == "Unavailable":
        sys.exit(f"The run did not answer with the memory: {run['status']}, memory {memory['state']}")
    print(f"asked '{question}' ({time.monotonic() - started:.1f} s); chosen by meaning: "
          f"{[item['text'] for item in memory['activeItems'] if item.get('byMeaning')]}")
    return run


def asked(client, question):
    """A question in a conversation of its own, answered; the memory part of the run."""
    return answered(client, question)["memory"]


def meaning(client, question, sentence):
    """The question has no keyword of the entry, and the entry is chosen by its meaning."""
    items = asked(client, question)["activeItems"]
    found = next((item for item in items if item["text"] == sentence), None)
    if found is None or not found.get("byMeaning") or found["matchedKeywords"]:
        sys.exit(f"'{question}' did not find the entry by its meaning: {found}")


def offered(client, question):
    """A large memory offers its closest entries also to a question about something else: there is no cut-off."""
    chosen = [item["text"] for item in asked(client, question)["activeItems"] if item.get("byMeaning")]
    if len(chosen) != OFFERED_ITEMS:
        sys.exit(f"'{question}' was offered {len(chosen)} entries, not {OFFERED_ITEMS}: {chosen}")


def recall(client, keyword, sentence):
    """The search by keywords alone: a question with the word finds the sentence, one without it does not."""
    if found_in_run(client, "What is the weather like today?", sentence) is not None:
        sys.exit("A question without the keyword took the sentence.")
    matched = found_in_run(client, f"What do you remember about {keyword}?", sentence)
    if matched != [keyword]:
        sys.exit(f"The question with the keyword did not find the sentence by it: {matched}")


def setup(client, state, link):
    setup_code = link.strip().split("#code=", 1)[1]
    enrolment = client.json("/api/session/setup/authenticator", {"setupCode": setup_code})
    state["password"] = secrets.token_urlsafe(24)
    state["secret"] = enrolment["secret"].replace(" ", "")
    client.call("/api/session/setup", {
        "password": state["password"], "setupCode": setup_code,
        "enrolmentId": enrolment["enrolmentId"], "code": code(state["secret"], state)})
    check_signed_in(client)


def main():
    step, base, state_file = sys.argv[1:4]
    client = Client(base)
    try:
        with open(state_file, encoding="utf-8") as source:
            state = json.load(source)
    except FileNotFoundError:
        state = {}
    if step == "setup":
        setup(client, state, sys.argv[4])
        client.jar.save(state_file + ".cookies", ignore_discard=True)
    elif step == "session":
        # The sign-in from before the step still holds: the session and the key ring are the same.
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        check_signed_in(client)
        check_memory(client, state)
    elif step == "remembered":
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        state["memory"] = sys.argv[4]
        check_memory(client, state)
    elif step == "login":
        client.call("/api/session/login",
                    {"password": state["password"], "code": code(state["secret"], state)}, expect=(204,))
        client.jar.save(state_file + ".cookies", ignore_discard=True)
        check_signed_in(client)
        check_memory(client, state)
    elif step == "vectors":
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        answer = client.json("/api/memory/vectors")
        if str(answer["state"]).lower() != sys.argv[4].lower() or answer["modelAvailable"]:
            sys.exit(f"Meaning search: {answer['state']}, model {answer['modelAvailable']}; expected {sys.argv[4]} without a model")
    elif step == "stand-in":
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        stand_in(client)
    elif step == "recall":
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        recall(client, sys.argv[4], sys.argv[5])
    elif step == "model-vectors":
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        answer = client.json("/api/memory/vectors")
        if str(answer["state"]).lower() != "ready" or not answer["modelAvailable"]:
            sys.exit(f"Meaning search: {answer['state']}, model available {answer['modelAvailable']}")
    elif step in ("ask", "meaning", "offered"):
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        {"ask": asked, "meaning": meaning, "offered": offered}[step](client, *sys.argv[4:])
    elif step in ("converse", "follow"):
        # "converse" opens a conversation, "follow" asks the next question in it.
        client.jar.load(state_file + ".cookies", ignore_discard=True)
        continued = state["conversation"] if step == "follow" else None
        state["conversation"] = answered(client, sys.argv[4], continued)["id"]
    elif step == "no-owner":
        answer = client.json("/api/session")
        if answer["state"] != "SetupRequired":
            sys.exit(f"An owner is still there: {answer['state']}")
    else:
        sys.exit(f"Unknown step {step}.")
    with open(state_file, "w", encoding="utf-8") as target:
        json.dump(state, target)
    print(f"{step}: ok")


if __name__ == "__main__":
    main()
