// Общее: меню, окна, запросы к серверу
window.kd = {
  async post(url, body) {
    const r = await fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF': document.querySelector('meta[name=csrf]').content },
      body: JSON.stringify(body ?? {})
    });
    const data = await r.json().catch(() => ({}));
    if (!r.ok) throw new Error(data.error || (r.status === 429 ? 'Слишком много запросов. Подожди минуту.' : 'Нет связи с сервером. Попробуй ещё раз.'));
    return data;
  },
  // Текст всегда вставляется как текст, а не как HTML
  el(tag, props = {}, ...kids) {
    const e = document.createElement(tag);
    for (const [k, v] of Object.entries(props)) k in e ? e[k] = v : e.setAttribute(k, v);
    e.append(...kids.filter(k => k != null));
    return e;
  },
  wait: ms => new Promise(r => setTimeout(r, ms)),
  // Старое содержимое уходит, новое появляется
  async swap(stage, ...nodes) {
    stage.classList.remove('enter'); stage.classList.add('leave');
    await kd.wait(200);
    stage.replaceChildren(...nodes.filter(n => n != null));
    stage.classList.remove('leave'); stage.classList.add('enter');
    stage.focus({ preventScroll: true });
  }
};
const burger = document.querySelector('.burger'), nav = document.getElementById('nav');
const menu = open => { nav.classList.toggle('open', open); burger.setAttribute('aria-expanded', open); };
burger.addEventListener('click', () => menu(!nav.classList.contains('open')));
document.addEventListener('keydown', e => { if (e.key === 'Escape') menu(false); });
document.addEventListener('click', e => {
  if (!e.target.closest('.top')) menu(false);
  const open = e.target.closest('[data-open]');
  if (open) {
    const d = document.getElementById(open.dataset.open);
    if (open.dataset.id) d.querySelector('[name=id]').value = open.dataset.id;
    d.showModal();
  }
  if (e.target.closest('[data-close]') || e.target.matches('dialog')) e.target.closest('dialog').close();
  if (e.target.closest('[data-print]')) window.print();
});
// Отметка шага в планировщике без перезагрузки страницы
document.addEventListener('submit', async e => {
  const f = e.target;
  if (!f.matches('.step')) return;
  e.preventDefault();
  const b = f.querySelector('button'), done = !f.classList.contains('done');
  b.disabled = true;
  const r = await fetch(f.action, { method: 'POST', body: new FormData(f) }).catch(() => null);
  b.disabled = false;
  if (!r?.ok || r.url.includes('/login')) return location.reload();
  f.classList.toggle('done', done);
  b.setAttribute('aria-pressed', done);
});
