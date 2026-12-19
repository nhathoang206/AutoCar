'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { test } = require('node:test');
const source = fs.readFileSync(path.join(__dirname, '../AutoCar.Web/wwwroot/js/staff-notifications.js'), 'utf8');

function fixture({ role = 'Admin', hidden = false, responses = [] } = {}) {
  const notice = { hidden: true }, message = { textContent: '' }, close = { addEventListener: (_, callback) => { close.click = callback; } };
  const elements = { '#admin-app': { dataset: { role } }, '#staff-order-notice': notice, '#staff-order-notice-message': message, '#staff-order-notice-close': close, 'meta[name=csrf-token]': { content: 'csrf-test-token' } };
  const events = {}, calls = [], intervals = new Map();
  let serial = 0;
  const document = { hidden, querySelector: key => elements[key], addEventListener: (name, callback) => { events[name] = callback; } };
  const context = {
    document, window: { addEventListener: (name, callback) => { events[name] = callback; } },
    setInterval: (callback, delay) => { assert.equal(delay, 10000); intervals.set(++serial, callback); return serial; },
    clearInterval: id => intervals.delete(id),
    fetch: async (url, options = {}) => {
      calls.push({ url, options });
      if (options.method === 'PUT') return { status: 204, ok: true };
      const result = responses.shift() ?? [];
      if (result instanceof Error) throw result;
      const status = result.status ?? 200;
      return { status, ok: status === 200, json: async () => result.rows ?? result };
    }
  };
  vm.runInNewContext(source, context);
  return { notice, message, close, calls, intervals, document, events, responses,
    tick: async () => { for (const callback of [...intervals.values()]) await callback(); },
    flush: () => new Promise(resolve => setImmediate(resolve)) };
}

test('Admin receives unread order notice; dismissal marks only that notice read with CSRF', async () => {
  const f = fixture({ responses: [[{ id: 1, message: 'Đơn đặt xe mới #11.' }]] });
  await f.flush();
  assert.equal(f.notice.hidden, false);
  assert.equal(f.message.textContent, 'Đơn đặt xe mới #11.');
  f.close.click();
  await f.flush();
  assert.equal(f.notice.hidden, true);
  const read = f.calls.find(x => x.options.method === 'PUT');
  assert.equal(read.url, '/gateway/notifications/1/read');
  assert.equal(read.options.headers['X-CSRF-TOKEN'], 'csrf-test-token');
});

test('Sales receives assignment notice; repeat polls do not queue duplicates', async () => {
  const row = { id: 2, message: 'Bạn được giao đơn #11.' };
  const f = fixture({ role: 'Sales', responses: [[row], [row]] });
  await f.flush();
  await f.tick();
  assert.equal(f.message.textContent, row.message);
  f.close.click();
  assert.equal(f.notice.hidden, true);
});

test('Multiple unread notices appear one by one without replacing the active notice', async () => {
  const f = fixture({ responses: [[{ id: 3, message: 'First' }, { id: 4, message: 'Second' }]] });
  await f.flush();
  assert.equal(f.message.textContent, 'First');
  f.close.click();
  assert.equal(f.notice.hidden, false);
  assert.equal(f.message.textContent, 'Second');
  f.close.click();
  assert.equal(f.notice.hidden, true);
});

test('Customer does not start staff polling', async () => {
  const f = fixture({ role: 'Customer' });
  await f.flush();
  assert.equal(f.calls.length, 0);
  assert.equal(f.intervals.size, 0);
});

test('Hidden tabs pause polling and check unread notices on return', async () => {
  const f = fixture({ hidden: true, responses: [[{ id: 5, message: 'While away' }]] });
  assert.equal(f.calls.length, 0);
  f.document.hidden = false;
  f.events.visibilitychange();
  await f.flush();
  assert.equal(f.notice.hidden, false);
});

test('Temporary failures retry; unauthorized responses stop polling', async () => {
  const f = fixture({ responses: [new Error('offline'), [{ id: 6, message: 'Recovered' }], { status: 401 }] });
  await f.flush();
  assert.equal(f.notice.hidden, true);
  await f.tick();
  assert.equal(f.message.textContent, 'Recovered');
  await f.tick();
  assert.equal(f.intervals.size, 0);
});

test('Returning through browser back/forward restarts polling', async () => {
  const f = fixture({ responses: [[], [{ id: 7, message: 'New assignment' }]] });
  await f.flush();
  f.events.pagehide();
  assert.equal(f.intervals.size, 0);
  f.events.pageshow({ persisted: true });
  await f.flush();
  assert.equal(f.intervals.size, 1);
  assert.equal(f.message.textContent, 'New assignment');
});

test('Message is rendered as plain text and malformed entries are ignored', async () => {
  const text = '<img src=x onerror=alert(1)>';
  const f = fixture({ responses: [[null, { id: -1, message: 'Invalid' }, { id: 8, message: text }]] });
  await f.flush();
  assert.equal(f.message.textContent, text);
  assert.equal(f.message.innerHTML, undefined);
});
