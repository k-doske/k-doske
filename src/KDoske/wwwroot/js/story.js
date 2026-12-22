// История с выбором. Путь запоминается, а конец проверяет сервер
const root = document.getElementById('story'), stage = root.querySelector('.stage');
const data = JSON.parse(document.getElementById('story-data').textContent);
let path = [];

function show(id) {
  const scene = data.scenes.find(s => s.id === id);
  if (!scene) return finish(data.endings.find(e => e.id === id));
  const list = kd.el('div', { className: 'choices' }, ...scene.choices.map((c, i) => kd.el('button', {
    type: 'button', textContent: c.text,
    onclick: e => { for (const b of list.children) b.disabled = true; path.push(i); show(c.next); }
  })));
  return kd.swap(stage, kd.el('p', { className: 'say', textContent: scene.text }), list);
}
async function finish(end) {
  const status = kd.el('p', { className: 'feedback', textContent: end.thought });
  const note = kd.el('p', { className: 'small' });
  await kd.swap(stage, kd.el('h2', { textContent: end.title }), kd.el('p', { className: 'say', textContent: end.text }), status, note,
    kd.el('div', { className: 'row' },
      kd.el('button', { type: 'button', className: 'btn chalky', textContent: 'Попробовать иначе', onclick: () => { path = []; show(data.scenes[0].id); } }),
      kd.el('a', { className: 'btn ghost', href: '/problems/' + root.dataset.problem, textContent: 'Что делать в жизни' }),
      kd.el('a', { className: 'btn ghost', href: '/stories', textContent: 'Другие истории' })));
  try {
    const r = await kd.post(`/api/stories/${root.dataset.id}/finish`, path);
    note.textContent = r.saved ? 'Конец записан в профиль.' : 'Войди в аккаунт, чтобы собирать открытые концы.';
  } catch (e) { note.textContent = e.message; }
}
show(data.scenes[0].id);
