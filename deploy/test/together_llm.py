# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
"""A stand-in model provider for the rehearsal (together.sh): OpenAI-compatible chat completions with fixed answers, no model.

Usage: together_llm.py <port>
Listens on loopback only; Caddy gives it its https name. Which answer it gives depends on who asks: Dictor's planning prompt gets a
fixed draft; Ratio, offered create_draft together with the owner's marked question, is told to call it; after the tool results it
says which order came back; anything else gets an empty memory entry list.
"""

import json
import re
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

ASK = "REHEARSAL-ORDER"
# Sentences of the two apps' own texts that tell the requests apart.
DICTOR_PROMPT = "Your answer is one JSON object"
TOOL_SUFFIX = "__create_draft"
PLAN = {"action": "draft", "templateKey": "note", "language": "de", "fields": {"title": "Probe"}, "body": "Ein fester Satz."}
ORDER_ID = re.compile(r'orderId[\\u0022"]*:[\\u0022"]*([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})')


def answer(request):
    messages = request.get("messages", [])
    text = lambda message: message.get("content") or ""
    system = "".join(text(message) for message in messages if message.get("role") == "system")
    last = text(messages[-1]) if messages else ""
    if DICTOR_PROMPT in system:
        return {"content": json.dumps(PLAN)}
    tools = [tool["function"]["name"] for tool in request.get("tools") or []]
    create = next((name for name in tools if name.endswith(TOOL_SUFFIX)), None)
    if create and ASK in last:
        arguments = json.dumps({"instruction": "Eine kurze Notiz.", "template": "note"})
        call = {"id": "call-1", "type": "function", "function": {"name": create, "arguments": arguments}}
        return {"content": None, "tool_calls": [call]}
    if create:
        found = ORDER_ID.search(last)
        return {"content": f"Order {found.group(1)}" if found else "No order."}
    return {"content": '{"entries":[]}'}


class Handler(BaseHTTPRequestHandler):
    def do_POST(self):
        request = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))))
        if not self.path.endswith("/chat/completions"):
            self.send_error(404)
            return
        message = {"role": "assistant", **answer(request)}
        body = json.dumps({
            "choices": [{"index": 0, "message": message, "finish_reason": "tool_calls" if "tool_calls" in message else "stop"}],
            "usage": {"prompt_tokens": 10, "completion_tokens": 5, "total_tokens": 15}}).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), Handler).serve_forever()
