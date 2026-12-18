// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A scripted fake of an OpenAI-compatible model server for the end-to-end test of Regista against a real Pennino
 * (scripts/e2e-pennino.ps1). No network beyond 127.0.0.1, no real model, no key. Two lanes, chosen by the request's model id:
 * the writing lane (Pennino's writing task) answers a fixed letter plan with the placeholder NAME-0001 and can be held until the test
 * releases it; the orchestration lane (Regista's orchestration task) answers the steps the test queued, one per request (a tool call
 * by the suffix of the offered function name, or a text), and a fixed text when the queue is empty. Every chat request is recorded.
 * @param port - first command-line argument: the loopback port to listen on (further arguments are ignored; the test script passes
 * its work root so it can recognise its own process)
 *
 * Control routes (all under /__control, only with the header X-E2E-Control: 1 and without an Origin header): POST reset, POST clear (the queued steps only), POST hold, POST release, POST orchestration
 * (body {steps: [...]}, a step is
 * {tool: "<suffix>", arguments: {...}} or {text: "..."}), GET requests?lane=writing|orchestration&after=n, GET state.
 */

import http from 'node:http';

const WritingModel = 'e2e-writer';
const OrchestrationModel = 'e2e-orchestrator';
const DefaultAnswer = 'E2E-DONE';
const NoToolAnswer = 'E2E-NO-TOOL ';
const HoldLimitMilliseconds = 110000;
const MaxBodyBytes = 8 * 1024 * 1024;
const Host = '127.0.0.1';
const ControlHeader = 'x-e2e-control';

const LetterPlan = JSON.stringify({
  action: 'draft',
  templateKey: 'letter',
  language: 'de',
  fields: {
    recipient: 'NAME-0001\nSeestrasse 5\n8002 Zürich',
    subject: 'Termin mit NAME-0001',
    salutation: 'Guten Tag',
    closing: 'Freundliche Grüsse',
  },
  body: 'Der Termin mit NAME-0001 steht.',
});

const port = Number.parseInt(process.argv[2] ?? '', 10);
if (!Number.isInteger(port) || port <= 0) {
  console.error('usage: node fake-llm-server.mjs <port>');
  process.exit(2);
}

const state = {
  requests: [],
  steps: [],
  held: false,
  waiters: [],
  callCounter: 0,
};

function laneOf(model) {
  if (model === WritingModel) return 'writing';
  if (model === OrchestrationModel) return 'orchestration';
  return 'other';
}

function releaseAll() {
  state.held = false;
  const waiters = state.waiters.splice(0);
  for (const wake of waiters) wake();
}

function waitWhileHeld() {
  if (!state.held) return Promise.resolve();
  return new Promise((resolve) => {
    const timer = setTimeout(resolve, HoldLimitMilliseconds);
    state.waiters.push(() => {
      clearTimeout(timer);
      resolve();
    });
  });
}

function completion(model, content, toolCalls) {
  const message = { role: 'assistant', content: content ?? '' };
  if (toolCalls) message.tool_calls = toolCalls;
  return {
    id: `e2e-${++state.callCounter}`,
    object: 'chat.completion',
    created: Math.floor(Date.now() / 1000),
    model,
    choices: [{ index: 0, message, finish_reason: toolCalls ? 'tool_calls' : 'stop' }],
    usage: { prompt_tokens: 10, completion_tokens: 10, total_tokens: 20 },
  };
}

function orchestrationAnswer(body) {
  const step = state.steps.shift();
  if (!step || step.text !== undefined) {
    return completion(body.model, step?.text ?? DefaultAnswer);
  }

  const offered = (body.tools ?? []).map((tool) => tool?.function?.name).filter(Boolean);
  const name = offered.find((candidate) => candidate.endsWith(`__${step.tool}`));
  if (!name) {
    return completion(body.model, NoToolAnswer + step.tool);
  }

  return completion(body.model, '', [
    {
      id: `call_${state.callCounter + 1}`,
      type: 'function',
      function: { name, arguments: JSON.stringify(step.arguments ?? {}) },
    },
  ]);
}

async function chatAnswer(body) {
  const lane = laneOf(body.model);
  state.requests.push({ lane, at: new Date().toISOString(), body });
  if (lane === 'writing') {
    await waitWhileHeld();
    return completion(body.model, LetterPlan);
  }

  if (lane === 'orchestration') {
    return orchestrationAnswer(body);
  }

  return completion(body.model ?? 'unknown', 'ok');
}

function send(response, status, payload) {
  const text = JSON.stringify(payload);
  response.writeHead(status, { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(text) });
  response.end(text);
}

function sendStream(response, payload) {
  const choice = payload.choices[0];
  const delta = { role: 'assistant', content: choice.message.content };
  if (choice.message.tool_calls) {
    delta.tool_calls = choice.message.tool_calls.map((call, index) => ({ index, ...call }));
  }

  response.writeHead(200, { 'Content-Type': 'text/event-stream', 'Cache-Control': 'no-cache' });
  const chunk = { ...payload, object: 'chat.completion.chunk', choices: [{ index: 0, delta, finish_reason: choice.finish_reason }] };
  response.write(`data: ${JSON.stringify(chunk)}\n\n`);
  response.write('data: [DONE]\n\n');
  response.end();
}

function readBody(request) {
  return new Promise((resolve, reject) => {
    const parts = [];
    let size = 0;
    request.on('data', (part) => {
      size += part.length;
      if (size > MaxBodyBytes) {
        reject(new Error('body too large'));
        request.destroy();
        return;
      }
      parts.push(part);
    });
    request.on('end', () => resolve(Buffer.concat(parts).toString('utf8')));
    request.on('error', reject);
  });
}

async function control(request, response, url) {
  if (request.headers[ControlHeader] !== '1' || request.headers.origin !== undefined) {
    send(response, 403, { error: 'control needs the test header and no Origin' });
    return;
  }

  const action = url.pathname.slice('/__control/'.length);
  if (request.method === 'GET' && action === 'requests') {
    const lane = url.searchParams.get('lane');
    const after = Number.parseInt(url.searchParams.get('after') ?? '0', 10) || 0;
    const all = state.requests.map((entry, index) => ({ index, ...entry }));
    send(response, 200, all.filter((entry) => entry.index >= after && (!lane || entry.lane === lane)));
    return;
  }

  if (request.method === 'GET' && action === 'state') {
    send(response, 200, { held: state.held, waiting: state.waiters.length, queued: state.steps.length, recorded: state.requests.length });
    return;
  }

  if (request.method !== 'POST') {
    send(response, 405, { error: 'method' });
    return;
  }

  const text = await readBody(request);
  switch (action) {
    case 'reset':
      releaseAll();
      state.steps = [];
      state.requests = [];
      break;
    case 'clear':
      state.steps = [];
      break;
    case 'hold':
      state.held = true;
      break;
    case 'release':
      releaseAll();
      break;
    case 'orchestration':
      state.steps.push(...(JSON.parse(text || '{}').steps ?? []));
      break;
    default:
      send(response, 404, { error: 'unknown control' });
      return;
  }

  send(response, 200, { ok: true, queued: state.steps.length, held: state.held });
}

const server = http.createServer(async (request, response) => {
  try {
    const url = new URL(request.url ?? '/', `http://${Host}:${port}`);
    if (url.pathname.startsWith('/__control/')) {
      await control(request, response, url);
      return;
    }

    if (request.method === 'GET' && url.pathname.endsWith('/models')) {
      send(response, 200, { object: 'list', data: [WritingModel, OrchestrationModel].map((id) => ({ id, object: 'model', owned_by: 'e2e' })) });
      return;
    }

    if (request.method === 'POST' && url.pathname.endsWith('/chat/completions')) {
      const body = JSON.parse(await readBody(request));
      const answer = await chatAnswer(body);
      if (body.stream) {
        sendStream(response, answer);
      } else {
        send(response, 200, answer);
      }
      return;
    }

    send(response, 404, { error: { message: 'not found' } });
  } catch (error) {
    send(response, 500, { error: { message: String(error?.message ?? error) } });
  }
});

server.listen(port, Host, () => console.log(`fake model server on http://${Host}:${port}`));
