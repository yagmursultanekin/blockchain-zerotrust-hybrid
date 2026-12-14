const loginView = document.getElementById('login-view');
const appView = document.getElementById('app-view');
const loginForm = document.getElementById('login-form');
const errorBox = document.getElementById('error');
const whoEl = document.getElementById('who');
const rolesEl = document.getElementById('roles');
const logoutBtn = document.getElementById('logout');
const recordForm = document.getElementById('record-form');
const recordMsg = document.getElementById('record-msg');
const recordsBody = document.getElementById('records-body');
const emptyEl = document.getElementById('empty');
const alarmEl = document.getElementById('alarm');
const verifyInfo = document.getElementById('verify-info');
const auditCard = document.getElementById('audit-card');
const auditBody = document.getElementById('audit-body');
const auditEmpty = document.getElementById('audit-empty');

const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' });
const EVENT_LABELS = {
  MUHURLEME: 'Hash mühürlendi',
  MANIPULASYON_ALARMI: 'Manipülasyon alarmı',
  BUTUNLUK_YENIDEN_SAGLANDI: 'Bütünlük yeniden sağlandı'
};
const EVENT_CLASSES = {
  MUHURLEME: 'status ok',
  MANIPULASYON_ALARMI: 'status bad',
  BUTUNLUK_YENIDEN_SAGLANDI: 'status pending'
};
const REFRESH_MS = 15000;

let isAdmin = false;
let refreshTimer = null;

function show(isLoggedIn) {
  loginView.hidden = isLoggedIn;
  appView.hidden = !isLoggedIn;
}

function setMessage(el, text, kind) {
  el.textContent = text;
  el.className = kind ? 'msg ' + kind : 'msg';
}

function startAutoRefresh() {
  stopAutoRefresh();
  refreshTimer = setInterval(async () => {
    await loadRecords();
    await loadAudit();
  }, REFRESH_MS);
}

function stopAutoRefresh() {
  if (refreshTimer) {
    clearInterval(refreshTimer);
    refreshTimer = null;
  }
}

function endSession(message) {
  stopAutoRefresh();
  sessionStorage.removeItem('token');
  show(false);
  if (message) setMessage(errorBox, message, 'error');
}

async function api(path, options = {}) {
  const token = sessionStorage.getItem('token');
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (token) headers['Authorization'] = 'Bearer ' + token;
  const res = await fetch(path, { ...options, headers });
  if (res.status === 401 && path !== '/api/auth/login') {
    endSession('Oturum süresi doldu, lütfen tekrar giriş yapın.');
  }
  return res;
}

function cell(text, className) {
  const td = document.createElement('td');
  td.textContent = text;
  if (className) td.className = className;
  return td;
}

function statusCell(k) {
  const td = document.createElement('td');
  const badge = document.createElement('span');
  if (k.durum === 'Dogrulandi') {
    badge.className = 'status ok';
    badge.textContent = 'Doğrulandı';
    badge.title = 'Zincir işlemi: ' + (k.muhurTx || '');
  } else if (k.durum === 'Bozulmus') {
    badge.className = 'status bad';
    badge.textContent = 'Bütünlük hatası';
    badge.title = 'SQL verisi zincirdeki mühürle uyuşmuyor.';
  } else {
    badge.className = 'status pending';
    badge.textContent = 'Mühürsüz';
    badge.title = 'Zincirde bu kayıt için mühür bulunamadı.';
  }
  td.append(badge);
  return td;
}

function renderRecords(records) {
  recordsBody.replaceChildren();
  emptyEl.hidden = records.length > 0;

  for (const k of records) {
    const tr = document.createElement('tr');
    if (k.durum === 'Bozulmus') {
      tr.className = 'tampered';
      const blocked = cell('Erişim engellendi: bütünlük doğrulaması başarısız');
      blocked.colSpan = 3;
      tr.append(blocked);
    } else {
      tr.append(
        cell(k.ad),
        cell(k.departman),
        cell(money.format(k.tutar), 'num')
      );
    }
    tr.append(
      cell(String(k.surum), 'num'),
      cell(new Date(k.guncellemeTarihiUtc).toLocaleString('tr-TR')),
      statusCell(k)
    );
    recordsBody.append(tr);
  }
}

function showAlarm(text) {
  alarmEl.textContent = text;
  alarmEl.hidden = !text;
}

async function loadRecords() {
  const res = await api('/api/kayitlar');

  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    renderRecords([]);
    verifyInfo.textContent = '';
    showAlarm(body.mesaj || 'Doğrulama yapılamadı, veri gösterilmedi.');
    return;
  }
  if (!res.ok) return;

  const records = await res.json();
  renderRecords(records);

  const broken = records.filter((k) => k.durum === 'Bozulmus').length;
  showAlarm(broken > 0
    ? 'Güvenlik alarmı: ' + broken + ' kayıtta SQL verisi blokzincirdeki mühürle uyuşmuyor. ' +
      'İlgili kayıtların içeriği güvenlik nedeniyle gösterilmiyor.'
    : '');

  const ms = res.headers.get('X-Dogrulama-Suresi-Ms');
  verifyInfo.textContent = records.length > 0 && ms !== null
    ? records.length + ' kayıt blokzincire karşı ' + ms + ' ms içinde doğrulandı. Sayfa 15 saniyede bir yenilenir.'
    : '';
}

async function loadAudit() {
  if (!isAdmin) return;
  const res = await api('/api/denetim');
  if (!res.ok) return;

  const items = await res.json();
  auditBody.replaceChildren();
  auditEmpty.hidden = items.length > 0;

  for (const d of items) {
    const tr = document.createElement('tr');

    const eventTd = document.createElement('td');
    const badge = document.createElement('span');
    badge.className = EVENT_CLASSES[d.olay] || 'status ok';
    badge.textContent = EVENT_LABELS[d.olay] || d.olay;
    eventTd.append(badge);

    tr.append(
      cell(new Date(d.zamanUtc).toLocaleString('tr-TR')),
      eventTd,
      cell(d.kullanici || '-'),
      cell(d.detay || '')
    );
    auditBody.append(tr);
  }
}

async function loadProfile() {
  const res = await api('/api/auth/me');
  if (!res.ok) return;
  const me = await res.json();
  const roles = me.roller || [];

  isAdmin = roles.includes('SistemYoneticisi');
  whoEl.textContent = me.email;
  rolesEl.textContent = roles.join(', ');
  auditCard.hidden = !isAdmin;
  show(true);

  await loadRecords();
  await loadAudit();
  startAutoRefresh();
}

loginForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  setMessage(errorBox, '', '');

  const res = await api('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email: loginForm.email.value, password: loginForm.password.value })
  });
  loginForm.password.value = '';

  if (!res.ok) {
    setMessage(errorBox, res.status === 401 ? 'E-posta veya parola hatalı.' : 'Bir hata oluştu.', 'error');
    return;
  }

  const data = await res.json();
  sessionStorage.setItem('token', data.token);
  await loadProfile();
});

recordForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  setMessage(recordMsg, 'Zincire mühürleniyor...', '');

  const res = await api('/api/kayitlar', {
    method: 'POST',
    body: JSON.stringify({
      ad: recordForm.ad.value,
      departman: recordForm.departman.value,
      tutar: Number(recordForm.tutar.value)
    })
  });

  if (res.status === 201) {
    recordForm.reset();
    setMessage(recordMsg, 'Kayıt eklendi ve zincire mühürlendi.', 'ok');
    await loadRecords();
    await loadAudit();
  } else if (res.status === 400) {
    setMessage(recordMsg, 'Girilen bilgiler geçersiz, lütfen kontrol edin.', 'error');
  } else if (res.status === 502) {
    setMessage(recordMsg, 'Kayıt zincire mühürlenemedi, bu yüzden oluşturulmadı. Blokzincir (Anvil) çalışıyor mu?', 'error');
  } else if (res.status !== 401) {
    setMessage(recordMsg, 'Kayıt eklenemedi.', 'error');
  }
});

logoutBtn.addEventListener('click', () => endSession(''));

if (sessionStorage.getItem('token')) {
  loadProfile();
} else {
  show(false);
}