import { test } from 'node:test';
import assert from 'node:assert/strict';
import { dhakaDay, dhakaTime, taka } from '../src/format.js';

test('the Dhaka report day flips at 18:00 UTC in December', () => {
  assert.equal(dhakaDay(new Date('2026-12-01T17:59:59Z')), '2026-12-01');
  assert.equal(dhakaDay(new Date('2026-12-01T18:00:00Z')), '2026-12-02');
});

test('receipt display stays in Dhaka when the cashier is overseas', () => {
  assert.match(dhakaTime('2026-12-01T18:02:00Z'), /2 Dec 2026, 00:02/);
});

test('positive, zero and negative taka display as whole amounts', () => {
  assert.equal(taka(0), '৳ 0');
  assert.equal(taka(88), '৳ 88');
  assert.equal(taka(-88), '৳ -88');
});
