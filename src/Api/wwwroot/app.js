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

const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' });

function show(isLoggedIn) {
  loginView.hidden = isLoggedIn;
  appView.hidden = !isLoggedIn;
}

function setMessage(el, text, kind) {
  el.textContent = text;
  el.className = kind ? 'msg ' + kind : 'msg';
}

function endSession(message) {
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

function sealCell(k) {
  const td = document.createElement('td');
  const badge = document.createElement('span');
  if (k.muhurTx) {
    badge.className = 'status ok';
    badge.textContent = 'Mühürlendi';
    badge.title = 'Zincir işlemi: ' + k.muhurTx;
  } else {
    badge.className = 'status pending';
    badge.textContent = 'Mühürsüz';
    badge.title = 'Bu kayıt zincire mühürlenmemiş.';
  }
  td.append(badge);
  return td;
}

function renderRecords(records) {
  recordsBody.replaceChildren();
  emptyEl.hidden = records.length > 0;
  for (const k of records) {
    const tr = document.createElement('tr');
    tr.append(
      cell(k.ad),
      cell(k.departman),
      cell(money.format(k.tutar), 'num'),
      cell(String(k.surum), 'num'),
      cell(new Date(k.guncellemeTarihiUtc).toLocaleString('tr-TR')),
      sealCell(k)
    );
    recordsBody.append(tr);
  }
}

async function loadRecords() {
  const res = await api('/api/kayitlar');
  if (res.ok) renderRecords(await res.json());
}

async function loadProfile() {
  const res = await api('/api/auth/me');
  if (!res.ok) return;
  const me = await res.json();
  whoEl.textContent = me.email;
  rolesEl.textContent = (me.roller || []).join(', ');
  show(true);
  await loadRecords();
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