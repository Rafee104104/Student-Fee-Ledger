import { test } from 'node:test';
import assert from 'node:assert/strict';
import { request } from '../src/api.js';

test('a payment keeps its idempotency key and JSON body', async context => {
  const body = { branchId: 2, amount: 200, receivedAt: null };
  const key = '71b5a8b4-75bf-43c3-bf08-07e767d36c5d';
  const receipt = { id: 1, receipt: '0020000001', amount: 200 };

  const fetch = context.mock.method(globalThis, 'fetch', async () =>
    Response.json(receipt, { status: 201 }),
  );

  const response = await request('/students/5/payments', {
    method: 'POST',
    body,
    headers: { 'Idempotency-Key': key },
  });

  const [url, options] = fetch.mock.calls[0].arguments;
  assert.equal(new URL(url).pathname, '/students/5/payments');
  assert.equal(options.method, 'POST');
  assert.equal(options.headers['Idempotency-Key'], key);
  assert.equal(options.headers['Content-Type'], 'application/json');
  assert.deepEqual(JSON.parse(options.body), body);
  assert.deepEqual(response, receipt);
});

test('cashiers see the original API validation error', async context => {
  const message = 'Amount exceeds the remaining due of 412 taka.';
  context.mock.method(globalThis, 'fetch', async () =>
    Response.json({ error: message }, { status: 422 }),
  );

  await assert.rejects(request('/students/5/payments'), { message });
});

test('a non-JSON error page still reports the HTTP status', async context => {
  context.mock.method(globalThis, 'fetch', async () =>
    new Response('Bad Gateway', { status: 502 }),
  );

  await assert.rejects(request('/programs'), /HTTP 502/);
});

test('network failure gives actionable feedback', async context => {
  context.mock.method(globalThis, 'fetch', async () => {
    throw new TypeError('Failed to fetch');
  });

  await assert.rejects(request('/branches'), /Cannot reach the server/);
});

test('a cancelled search stays distinguishable from a network failure', async context => {
  const abort = new DOMException('Search superseded', 'AbortError');
  context.mock.method(globalThis, 'fetch', async () => {
    throw abort;
  });

  await assert.rejects(request('/students?q=A'), { name: 'AbortError' });
});
