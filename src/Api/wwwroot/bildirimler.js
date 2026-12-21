const bldList = document.getElementById('notif-list');
const bldEmpty = document.getElementById('notif-empty');
const bldBadge = document.getElementById('notif-badge');
const bldMarkAll = document.getElementById('notif-mark-all');
const bldMiniCard = document.getElementById('mini-notif-card');
const bldMiniList = document.getElementById('mini-notif-list');
const bldMiniMarkAll = document.getElementById('mini-notif-mark-all');

const BLD_REFRESH_MS = 10000;
let bldItems = [];
let bldUnread = 0;
let bldTimer = null;

// Sunucu saati "Z" olmadan gelebilir; UTC kabul edilir
function bldDate(value) {
  const s = String(value);
  return new Date(/Z|[+-]\d\d:\d\d$/.test(s) ? s : s + 'Z');
}

function bldText(b) {
  let veri = {};
  try { veri = JSON.parse(b.veri || '{}'); } catch { /* bozuk veri yoksayılır */ }

  const vars = {
    no: veri.no ?? '',
    acan: veri.acan ?? '',
    turAd: veri.tur ? i18n.t('talep.tur.' + veri.tur) : '',
    eski: typeof veri.eski === 'number' ? money.format(veri.eski) : '',
    yeni: typeof veri.yeni === 'number' ? money.format(veri.yeni) : ''
  };

  const key = 'notif.' + b.tur;
  const text = i18n.t(key, vars);
  return text === key ? i18n.t('notif.unknown') : text;
}

function bldRenderList(listEl, items) {
  listEl.replaceChildren();

  for (const b of items) {
    const li = document.createElement('li');
    li.className = 'notif-item' + (b.okundu ? '' : ' unread');

    const text = document.createElement('span');
    text.className = 'notif-text';
    text.textContent = bldText(b);

    const time = document.createElement('span');
    time.className = 'notif-time';
    time.textContent = bldDate(b.zamanUtc).toLocaleString(i18n.locale());

    li.append(text, time);

    if (!b.okundu) {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'secondary small';
      btn.textContent = i18n.t('notif.markOne');
      btn.addEventListener('click', () => bldMarkOne(b.id));
      li.append(btn);
    }

    listEl.append(li);
  }
}

function bldRender() {
  bldRenderList(bldList, bldItems);
  bldRenderList(bldMiniList, bldItems);
  bldEmpty.hidden = bldItems.length > 0;
  bldMiniCard.hidden = bldItems.length === 0;
  bldBadge.textContent = String(bldUnread);
  bldBadge.hidden = bldUnread === 0;
}

async function loadBildirimler() {
  const res = await api('/api/bildirimler');
  if (!res.ok) return;

  const data = await res.json();
  bldItems = data.bildirimler || [];
  bldUnread = data.okunmamis || 0;
  bldRender();
}

async function bldMarkOne(id) {
  await api('/api/bildirimler/' + id + '/okundu', { method: 'POST' });
  await loadBildirimler();
}

async function bldMarkAllRead() {
  await api('/api/bildirimler/okundu-hepsi', { method: 'POST' });
  await loadBildirimler();
}

function bldStop() {
  if (bldTimer) {
    clearInterval(bldTimer);
    bldTimer = null;
  }
}

bldMarkAll.addEventListener('click', bldMarkAllRead);
bldMiniMarkAll.addEventListener('click', bldMarkAllRead);

document.addEventListener('sessionstart', () => {
  loadBildirimler();
  bldStop();
  bldTimer = setInterval(loadBildirimler, BLD_REFRESH_MS);
});

document.addEventListener('sessionend', () => {
  bldStop();
  bldItems = [];
  bldUnread = 0;
  bldRender();
});

document.addEventListener('langchange', bldRender);