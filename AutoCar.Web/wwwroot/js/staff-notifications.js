'use strict';
(() => {
  const app = document.querySelector('#admin-app');
  const notice = document.querySelector('#staff-order-notice');
  if (!app || !notice || !['Admin', 'Sales'].includes(app.dataset.role)) return;

  const message = document.querySelector('#staff-order-notice-message');
  const close = document.querySelector('#staff-order-notice-close');
  const queued = new Set();
  const pending = [];
  let current = null;
  let busy = false;
  let stopped = false;

  function showNext() {
    if (current || !pending.length || stopped || document.hidden) return;
    current = pending.shift();
    message.textContent = current.message;
    notice.hidden = false;
  }

  async function poll() {
    if (busy || stopped || document.hidden) return;
    busy = true;
    try {
      const response = await fetch('/gateway/notifications/staff-orders', {
        credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' }
      });
      if (response.status === 401 || response.status === 403) { stop(); return; }
      if (!response.ok) return;
      const rows = await response.json();
      if (!Array.isArray(rows)) return;
      for (const row of rows) {
        if (!row || !Number.isInteger(row.id) || row.id <= 0 || typeof row.message !== 'string' || queued.has(row.id)) continue;
        queued.add(row.id);
        pending.push(row);
      }
      showNext();
    } catch {
      // Keep unread notifications on the server and retry on the next poll.
    } finally { busy = false; }
  }

  close.addEventListener('click', () => {
    if (!current) return;
    const id = current.id;
    current = null;
    notice.hidden = true;
    const csrf = document.querySelector('meta[name=csrf-token]')?.content;
    fetch('/gateway/notifications/' + id + '/read', {
      method: 'PUT', credentials: 'same-origin', headers: { 'X-CSRF-TOKEN': csrf || '' }
    }).then(response => { if (response.status === 401 || response.status === 403) stop(); }).catch(() => {});
    showNext();
  });

  let timer = setInterval(poll, 10000);
  function stop() { stopped = true; clearInterval(timer); }
  document.addEventListener('visibilitychange', () => { if (!document.hidden) { showNext(); poll(); } });
  window.addEventListener('pagehide', stop);
  window.addEventListener('pageshow', event => {
    if (event.persisted) { stopped = false; timer = setInterval(poll, 10000); poll(); }
  });
  poll();
})();
