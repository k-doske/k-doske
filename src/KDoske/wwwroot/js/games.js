// Экран игры. Браузер только показывает и отправляет ходы, правила и очки живут на сервере
const root = document.getElementById('game'), stage = root.querySelector('.stage'), kind = root.dataset.kind;
let game = null, timer = 0, busy = false;
const { el } = kd;

async function start() {
  if (busy) return; busy = true;
  try { game = await kd.post(`/api/games/${kind}/start`); busy = false; await render(); }
  catch (e) { busy = false; fail(e); }
}
async function move(m) {
  if (busy) return null; busy = true; clearInterval(timer);
  for (const b of stage.querySelectorAll('button')) b.disabled = true;
  try { return game = await kd.post(`/api/games/${game.id}/move`, { step: game.step, ...m }); }
  catch (e) { fail(e); return null; }
  finally { busy = false; }
}
function fail(e) {
  kd.swap(stage, el('h2', { textContent: 'Не получилось' }), el('p', { textContent: e.message }),
    el('button', { type: 'button', className: 'btn chalky', textContent: 'Начать заново', onclick: start }));
}
const feedback = () => game.feedback ? el('p', { className: 'feedback' + (game.good ? '' : ' bad'), role: 'status', textContent: game.feedback }) : null;
const render = () => game.finished ? over() : screens[kind](game.view);

function over() {
  const v = game.view, best = el('div', { className: 'score', textContent: game.score });
  return kd.swap(stage, el('h2', { textContent: kind === 'night' ? 'Утро, 07:00' : 'Итог' }), best,
    el('p', { textContent: 'очков из 100' + (v.slept ? `. Сон: ${v.slept}, знания: ${v.knowledge}, спокойствие: ${v.calm}` : '') }),
    kind === 'board' ? el('p', { className: 'feedback', textContent: game.score >= 80 ? 'Ты спокойно держишься у доски.' : game.score >= 50 ? 'Неплохо. Самые сильные ответы начинаются с того, что ты знаешь.' : 'Попробуй ещё раз: ищи ответы, где ты говоришь спокойно и по делу.' }) : feedback(),
    el('p', { className: 'small', textContent: game.saved ? 'Результат сохранён в аккаунте.' : 'Результат не сохранён: для этого нужен аккаунт.' }),
    el('div', { className: 'row' }, el('button', { type: 'button', className: 'btn chalky', textContent: 'Ещё раз', onclick: start }),
      game.saved ? el('a', { className: 'btn ghost', href: '/rating?game=' + kind, textContent: 'Рейтинг' }) : el('a', { className: 'btn ghost', href: '/login?returnUrl=/games/' + kind, textContent: 'Войти' })));
}
const meter = (name, value) => el('div', {}, name, el('b', { textContent: value }), el('progress', { max: 100, value, ariaLabel: name }));

const screens = {
  night(v) {
    return kd.swap(stage,
      el('div', { className: 'meters' }, el('div', {}, 'Время', el('b', { textContent: v.time }), el('small', { textContent: `если лечь сейчас: ${v.sleepNow} сна` })),
        meter('Силы', v.energy), meter('Знания', v.knowledge), meter('Спокойствие', v.calm)),
      v.surprise ? el('h2', { textContent: v.surprise }) : el('h2', { textContent: 'Что делаешь?' }),
      el('div', { className: 'choices grid' }, ...v.actions.map(a => el('button', { type: 'button', onclick: async () => { if (await move({ choice: a.id })) render(); } },
        a.title, a.minutes ? el('small', { textContent: a.minutes + ' мин' }) : null))),
      feedback());
  },
  async board(v) {
    if (!v.text) return; // разбор ответа уже на экране
    const bar = el('progress', { className: 'timer', max: v.seconds, value: v.seconds, ariaLabel: 'Осталось времени' });
    const left = el('span', { textContent: v.seconds + ' с' }), end = Date.now() + v.seconds * 1000;
    const list = el('div', { className: 'choices' }, ...v.answers.map((t, i) => el('button', { type: 'button', textContent: t, onclick: () => answer(String(i)) })));
    await kd.swap(stage, el('div', { className: 'bar' }, el('span', { textContent: `Вопрос ${v.round} из ${v.rounds}` }), el('span', { textContent: `Очки: ${v.points}` }), left), bar,
      el('p', { className: 'say', textContent: v.text }), list);
    async function answer(choice) {
      list.children[choice]?.classList.add('picked');
      if (!await move({ choice })) return;
      list.after(feedback(), el('div', { className: 'row' }, el('button', { type: 'button', className: 'btn chalky', textContent: game.finished ? 'Итог' : 'Дальше',
        onclick: async () => { if (game.finished) over(); else if (await move({ choice: 'next' })) render(); } })));
      stage.querySelector('.row .btn').focus();
    }
    clearInterval(timer);
    timer = setInterval(() => {
      const s = Math.max(0, (end - Date.now()) / 1000);
      bar.value = s; left.textContent = Math.ceil(s) + ' с';
      if (s <= 0) { clearInterval(timer); answer('timeout'); }
    }, 100);
  },
  async memory(v) {
    let answer = [];
    const hint = el('p', { className: 'say', role: 'status', textContent: 'Смотри и запоминай' });
    const pads = el('div', { className: 'pads' }, ...v.cards.map((t, i) => el('button', { type: 'button', disabled: true, textContent: t, onclick: e => press(i, e.currentTarget) })));
    const say = feedback();
    await kd.swap(stage, el('div', { className: 'bar' }, el('span', { textContent: `Уровень ${v.level} из ${v.levels}` }), el('span', { textContent: `Очки: ${v.points}` }), el('span', { textContent: `Попыток: ${v.lives}` })), hint, pads, say);
    const id = game.id, step = game.step;
    await kd.wait(say ? 1300 : 700);
    for (const i of v.sequence) {
      if (game.id !== id || game.step !== step) return;
      pads.children[i].classList.add('lit'); await kd.wait(v.showMs);
      pads.children[i].classList.remove('lit'); await kd.wait(180);
    }
    hint.textContent = `Теперь повтори: 0 из ${v.sequence.length}`;
    pads.classList.add('live');
    for (const b of pads.children) b.disabled = false;
    async function press(i, b) {
      if (busy || answer.length >= v.sequence.length) return;
      answer.push(i); b.classList.add('lit'); setTimeout(() => b.classList.remove('lit'), 160);
      hint.textContent = `Теперь повтори: ${answer.length} из ${v.sequence.length}`;
      if (answer.length === v.sequence.length && await move({ sequence: answer })) render();
    }
  }
};
stage.querySelector('[data-start]').addEventListener('click', start);
