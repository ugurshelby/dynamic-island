// The docked panel behaves like the app: it opens when the pointer reaches the
// edge and closes a moment after the pointer leaves. Without scripts it stays open.
const dock = document.querySelector('.dock');
const toggle = dock.querySelector('button');
let timer;

document.documentElement.classList.add('js');

function set(open) {
  clearTimeout(timer);
  dock.classList.toggle('closed', !open);
  toggle.setAttribute('aria-expanded', String(open));
}

toggle.addEventListener('click', event => {
  // The pointer has already opened it, so a mouse click must not close it again.
  if (event.detail && matchMedia('(hover: hover)').matches) return set(true);
  set(dock.classList.contains('closed'));
});

document.querySelector('.desktop').addEventListener('pointermove', event => {
  if (event.pointerType !== 'mouse') return;
  const box = dock.getBoundingClientRect();
  const closed = dock.classList.contains('closed');
  const near = event.clientX - box.left < (closed ? 56 : box.width) &&
    event.clientY > box.top && event.clientY < box.bottom;
  if (near) {
    clearTimeout(timer);
    timer = undefined;
    if (closed) timer = setTimeout(set, 120, true);
    dock.dataset.visited = 'true';
  } else if (!closed && dock.dataset.visited && !timer) {
    timer = setTimeout(set, 600, false);
  }
});
