// Живая доска: мел с зерном, губка, рисунок остаётся в этом браузере
const board = document.getElementById('board'), canvas = document.getElementById('chalk'), ctx = canvas.getContext('2d');
const KEY = 'kd-board';
let color = '#F8F7EE', erase = false, last = null, ratio = 1;

function fit() {
  const keep = canvas.width ? canvas.toDataURL() : localStorage.getItem(KEY);
  const box = canvas.getBoundingClientRect();
  ratio = Math.min(devicePixelRatio || 1, 2);
  canvas.width = box.width * ratio; canvas.height = box.height * ratio;
  if (!keep) return;
  const img = new Image();
  img.onload = () => ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
  img.src = keep;
}
function point(e) {
  const b = canvas.getBoundingClientRect();
  return { x: (e.clientX - b.left) * ratio, y: (e.clientY - b.top) * ratio };
}
function stroke(a, b) {
  if (erase) {
    ctx.globalCompositeOperation = 'destination-out';
    ctx.lineWidth = 46 * ratio; ctx.lineCap = 'round';
    ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
    ctx.globalCompositeOperation = 'source-over';
    return;
  }
  // Мел оставляет не сплошную линию, а россыпь крупинок
  const len = Math.hypot(b.x - a.x, b.y - a.y), n = Math.max(1, len / (1.2 * ratio)), w = 3.2 * ratio;
  ctx.fillStyle = color;
  for (let i = 0; i < n; i++) {
    const x = a.x + (b.x - a.x) * i / n, y = a.y + (b.y - a.y) * i / n;
    for (let k = 0; k < 7; k++) {
      ctx.globalAlpha = .25 + Math.random() * .6;
      ctx.fillRect(x + (Math.random() - .5) * w * 2, y + (Math.random() - .5) * w * 2, ratio * 1.3, ratio * 1.3);
    }
  }
  ctx.globalAlpha = 1;
}
function save() { try { localStorage.setItem(KEY, canvas.toDataURL()); } catch { /* память браузера заполнена */ } }

canvas.addEventListener('pointerdown', e => {
  canvas.setPointerCapture(e.pointerId);
  board.classList.add('used');
  last = point(e); stroke(last, last);
});
canvas.addEventListener('pointermove', e => {
  if (!last) return;
  const all = e.getCoalescedEvents?.();
  for (const p of all?.length ? all : [e]) { const q = point(p); stroke(last, q); last = q; }
});
for (const t of ['pointerup', 'pointercancel']) canvas.addEventListener(t, () => { if (last) save(); last = null; });

const tools = [...document.querySelectorAll('.chalk,.sponge')];
for (const t of tools) t.addEventListener('click', () => {
  erase = 'erase' in t.dataset; color = t.dataset.color || color;
  for (const o of tools) { o.classList.toggle('on', o === t); o.setAttribute('aria-pressed', o === t); }
});
document.querySelector('[data-clear]').addEventListener('click', () => {
  canvas.animate([{ opacity: 1 }, { opacity: 0 }], 300);
  setTimeout(() => {
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    localStorage.removeItem(KEY); board.classList.remove('used');
  }, 290);
});
if (localStorage.getItem(KEY)) board.classList.add('used');
fit();
let width = innerWidth;
addEventListener('resize', () => { if (innerWidth !== width) { width = innerWidth; fit(); } });
