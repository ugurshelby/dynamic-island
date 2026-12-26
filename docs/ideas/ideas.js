// One page asks everything and keeps it in memory. Nothing leaves the browser before "Send answers".
// The answers go to a Google Form. While its address is empty, the page says that it is a draft
// and shows the answers instead of sending them.
const FORM = {
  action: 'https://docs.google.com/forms/d/e/1FAIpQLSdQucPZiCh08jHg2ORoCKTNBpt-JAirac_C2SffIhbstUalgA/formResponse',
  fields: {
    lang: 'entry.753538553', order: 'entry.1973586308', from: 'entry.1454908092', use: 'entry.1001190393', system: 'entry.1155311421', problem: 'entry.1189884675',
    often: 'entry.1738119161', tried: 'entry.990405838', scenes: 'entry.689844784', shelves: 'entry.1999437672', ai: 'entry.1459797399', buyScenes: 'entry.707610728',
    buyShelves: 'entry.1596657635', buyAi: 'entry.1921853511', choice: 'entry.228889288', reason: 'entry.726646149', email: 'entry.1963707043', session: 'entry.1839672703'
  }
};
const page = document.querySelector('main.test'), form = page.querySelector('form');
const ideas = ['scenes', 'shelves', 'ai'];

// Every order has the same chance. A fixed order would favour the first idea.
function shuffle(list) {
  const out = [...list];
  for (let i = out.length - 1; i > 0; i--) {
    const limit = Math.floor(2 ** 32 / (i + 1)) * (i + 1);
    let n; do n = crypto.getRandomValues(new Uint32Array(1))[0]; while (n >= limit);
    [out[i], out[n % (i + 1)]] = [out[n % (i + 1)], out[i]];
  }
  return out;
}
const order = shuffle(ideas);
const from = /^[a-z0-9-]{1,20}$/.exec(new URLSearchParams(location.search).get('from') ?? '')?.[0] ?? 'direct';
// Changing the language keeps the channel, or a friend would be counted as a stranger.
if (from !== 'direct') for (const link of document.querySelectorAll('.island a[hreflang]')) link.search = '?from=' + from;

// The same order is used for the pictures, the prices and the final choice.
for (const place of page.querySelectorAll('[data-ordered]')) {
  const end = document.createElement('i');
  place.querySelector('[data-idea]').before(end);
  for (const idea of order) end.before(place.querySelector(`[data-idea="${idea}"]`));
  end.remove();
}

const steps = [...page.querySelectorAll('.step')];
let at = 0;
function show(n) {
  at = n;
  steps.forEach((step, i) => step.hidden = i !== n);
  const count = steps[n].querySelector('.count');
  if (count) count.textContent = page.dataset.count.replace('{n}', n).replace('{all}', steps.length - 1);
  steps[n].querySelector('.problem')?.remove();
  scrollTo(0, 0);
  if (n) steps[n].focus({ preventScroll: true });
}

function complete(step) {
  const names = new Set([...step.querySelectorAll('[required]')].map(i => i.name));
  const refuse = (field, text) => {
    let note = step.querySelector('.problem');
    if (!note) {
      note = document.createElement('p'); note.className = 'problem'; note.setAttribute('role', 'alert');
      step.querySelector('.move').before(note);
    }
    note.textContent = text;
    (field instanceof RadioNodeList ? field[0] : field).focus();
    return false;
  };
  for (const name of names) if (!form.elements[name].value?.trim()) return refuse(form.elements[name], page.dataset.missing);
  const mail = step.querySelector('[name=email]');
  if (mail && !mail.value.trim() && form.elements.session.checked) return refuse(mail, page.dataset.needmail);
  for (const input of step.querySelectorAll('input[type=email]')) if (!input.reportValidity()) return false;
  return true;
}

function answers() {
  const data = { lang: document.documentElement.lang, order: order.join('-'), from };
  for (const key of Object.keys(FORM.fields)) if (!(key in data)) data[key] = (form.elements[key]?.type === 'checkbox'
    ? (form.elements[key].checked ? 'yes' : '') : form.elements[key]?.value ?? '').trim();
  return data;
}

page.addEventListener('click', event => {
  if (event.target.closest('.back')) show(at - 1);
  else if (event.target.closest('.next') && complete(steps[at])) show(at + 1);
});
form.addEventListener('submit', event => {
  event.preventDefault();
  if (at < steps.length - 1) { if (complete(steps[at])) show(at + 1); return; }
  if (!complete(steps[at]) || form.elements.website.value) return;
  const data = answers();
  if (!FORM.action) {
    let out = page.querySelector('pre');
    if (!out) steps[at].append(out = document.createElement('pre'));
    out.textContent = JSON.stringify(data, null, 2);
    return;
  }
  // An ordinary form post opens Google's own confirmation, so nobody is told "sent" when it was not.
  const post = document.createElement('form');
  post.method = 'post'; post.action = FORM.action;
  for (const [key, value] of Object.entries(data)) {
    const input = document.createElement('input');
    input.type = 'hidden'; input.name = FORM.fields[key]; input.value = value; post.append(input);
  }
  document.body.append(post); post.submit();
});
page.querySelector('.draft').hidden = !!FORM.action;
page.querySelector('.noscript').remove();
form.hidden = false;
show(0);
