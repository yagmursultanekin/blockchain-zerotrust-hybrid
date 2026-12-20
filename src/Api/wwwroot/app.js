const loginView = document.getElementById('login-view');
const appView = document.getElementById('app-view');
const loginForm = document.getElementById('login-form');
const errorBox = document.getElementById('error');
const whoEl = document.getElementById('who');
const rolesEl = document.getElementById('roles');
const logoutBtn = document.getElementById('logout');
const recordForm = document.getElementById('record-form');
const formTitle = document.getElementById('form-title');
const submitBtn = document.getElementById('submit-btn');
const cancelBtn = document.getElementById('cancel-btn');
const recordMsg = document.getElementById('record-msg');
const recordsBody = document.getElementById('records-body');
const emptyEl = document.getElementById('empty');
const alarmEl = document.getElementById('alarm');
const verifyInfo = document.getElementById('verify-info');
const auditCard = document.getElementById('audit-card');
const auditBody = document.getElementById('audit-body');
const auditEmpty = document.getElementById('audit-empty');

// Profil kartı
const profForm = document.getElementById('profile-form');
const profAd = document.getElementById('p-ad');
const profSoyad = document.getElementById('p-soyad');
const profEmail = document.getElementById('p-email');
const profMaas = document.getElementById('p-maas');
const profPass = document.getElementById('p-pass');
const profPassWrap = document.getElementById('p-pass-wrap');
const profHint = document.getElementById('p-hint');
const profMsg = document.getElementById('profile-msg');

// Parola değiştirme kartı
const pwForm = document.getElementById('password-form');
const pwCurrent = document.getElementById('pw-current');
const pwNew = document.getElementById('pw-new');
const pwRepeat = document.getElementById('pw-repeat');
const pwMsg = document.getElementById('password-msg');

// Para birimi seçili dile göre biçimlenir (kritik.js de aynı nesneyi kullanabilir)
const money = {
  format: (value) =>
    new Intl.NumberFormat(i18n.locale(), { style: 'currency', currency: 'TRY' }).format(value)
};

const EVENT_CLASSES = {
  MUHURLEME: 'status ok',
  KAYIT_GUNCELLENDI: 'status ok',
  MANIPULASYON_ALARMI: 'status bad',
  BUTUNLUK_YENIDEN_SAGLANDI: 'status pending',
  KRITIK_PARAMETRE_ALARMI: 'status bad',
  KAYIT_SILINMIS: 'status bad'
};
const REFRESH_MS = 15000;
const ADMIN_TABS = ['talep', 'denetim'];

let isAdmin = false;
let refreshTimer = null;
let editing = null;
let activeTab = 'kayitlar';

// Dil değişince yeniden çizebilmek için son veriler burada tutulur
const uiState = {
  email: '',
  roles: [],
  records: [],
  verifyMs: null,
  unavailable: false,
  audit: [],
  profile: null
};

function show(isLoggedIn) {
  loginView.hidden = isLoggedIn;
  appView.hidden = !isLoggedIn;
}

function setMessage(el, text, kind) {
  el.textContent = text;
  el.className = kind ? 'msg ' + kind : 'msg';
}

// Sekme değiştirme: yalnızca seçilen panel görünür. Yönetici sekmeleri yöneticiye açık.
function showTab(name) {
  if (ADMIN_TABS.includes(name) && !isAdmin) name = 'kayitlar';
  activeTab = name;
  document.querySelectorAll('[data-tab]').forEach((btn) => {
    btn.setAttribute('aria-selected', String(btn.dataset.tab === name));
  });
  document.querySelectorAll('.tab-panel').forEach((panel) => {
    panel.hidden = panel.id !== 'panel-' + name;
  });
}

// Sunucu mesajı yalnızca Türkçe; İngilizce modda istemci metni kullanılır
function serverMessage(body, fallbackKey) {
  const fromServer = i18n.getLang() === 'tr' ? body.mesaj : null;
  return fromServer || i18n.t(fallbackKey);
}

function roleName(role) {
  const key = 'role.' + role;
  const text = i18n.t(key);
  return text === key ? role : text;
}

function eventLabel(code) {
  const key = 'event.' + code;
  const text = i18n.t(key);
  return text === key ? code : text;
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

function updateFormTexts() {
  if (editing) {
    formTitle.textContent = i18n.t('rec.editTitle', { v: editing.surum });
    submitBtn.textContent = i18n.t('rec.update');
  } else {
    formTitle.textContent = i18n.t('rec.newTitle');
    submitBtn.textContent = i18n.t('rec.save');
  }
}

function startEdit(k) {
  showTab('kayitlar');
  editing = { id: k.id, surum: k.surum };
  recordForm.ad.value = k.ad;
  recordForm.departman.value = k.departman;
  recordForm.tutar.value = k.tutar;
  updateFormTexts();
  cancelBtn.hidden = false;
  setMessage(recordMsg, '', '');
  recordForm.ad.focus();
  recordForm.scrollIntoView({ behavior: 'smooth', block: 'center' });
}

function stopEdit() {
  editing = null;
  recordForm.reset();
  updateFormTexts();
  cancelBtn.hidden = true;
}

function endSession(message, kind = 'error') {
  stopAutoRefresh();
  stopEdit();
  sessionStorage.removeItem('token');
  uiState.profile = null;
  profForm.reset();
  pwForm.reset();
  profPassWrap.hidden = true;
  setMessage(profMsg, '', '');
  setMessage(pwMsg, '', '');
  isAdmin = false;
  showTab('kayitlar');
  show(false);
  if (message) setMessage(errorBox, message, kind);
}

async function api(path, options = {}) {
  const token = sessionStorage.getItem('token');
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (token) headers['Authorization'] = 'Bearer ' + token;
  const res = await fetch(path, { ...options, headers });
  if (res.status === 401 && path !== '/api/auth/login') {
    endSession(i18n.t('session.expired'));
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
    badge.textContent = i18n.t('status.ok');
    badge.title = i18n.t('status.okTitle', { tx: k.muhurTx || '' });
  } else if (k.durum === 'Bozulmus') {
    badge.className = 'status bad';
    badge.textContent = i18n.t('status.bad');
    badge.title = i18n.t('status.badTitle');
  } else {
    badge.className = 'status pending';
    badge.textContent = i18n.t('status.pending');
    badge.title = i18n.t('status.pendingTitle');
  }
  td.append(badge);
  return td;
}

function actionCell(k) {
  const td = document.createElement('td');
  // Yalnızca bütünlüğü doğrulanmış kayıtlar düzenlenebilir
  if (k.durum === 'Dogrulandi') {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'secondary small';
    btn.textContent = i18n.t('rec.edit');
    btn.addEventListener('click', () => startEdit(k));
    td.append(btn);
  }
  return td;
}

function renderRecords(records) {
  recordsBody.replaceChildren();
  emptyEl.hidden = records.length > 0;

  for (const k of records) {
    const tr = document.createElement('tr');
    if (k.durum === 'Bozulmus') {
      tr.className = 'tampered';
      const blocked = cell(i18n.t('rec.blocked'));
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
      cell(new Date(k.guncellemeTarihiUtc).toLocaleString(i18n.locale())),
      statusCell(k),
      actionCell(k)
    );
    recordsBody.append(tr);
  }
}

function renderAlarm() {
  let text = '';
  if (uiState.unavailable) {
    text = i18n.t('alarm.unavailable');
  } else {
    const broken = uiState.records.filter((k) => k.durum === 'Bozulmus').length;
    if (broken > 0) text = i18n.t('alarm.broken', { n: broken });
  }
  alarmEl.textContent = text;
  alarmEl.hidden = !text;
}

function renderVerifyInfo() {
  const visible = !uiState.unavailable && uiState.records.length > 0 && uiState.verifyMs !== null;
  verifyInfo.textContent = visible
    ? i18n.t('verify.info', { n: uiState.records.length, ms: uiState.verifyMs })
    : '';
}

function renderAudit(items) {
  auditBody.replaceChildren();
  auditEmpty.hidden = items.length > 0;

  for (const d of items) {
    const tr = document.createElement('tr');

    const eventTd = document.createElement('td');
    const badge = document.createElement('span');
    badge.className = EVENT_CLASSES[d.olay] || 'status ok';
    badge.textContent = eventLabel(d.olay);
    eventTd.append(badge);

    tr.append(
      cell(new Date(d.zamanUtc).toLocaleString(i18n.locale())),
      eventTd,
      cell(d.kullanici || '-'),
      cell(d.detay || '')
    );
    auditBody.append(tr);
  }
}

function renderWho() {
  whoEl.textContent = uiState.email;
  rolesEl.textContent = uiState.roles.map(roleName).join(', ');
}

// Profil formunu sunucudan gelen değerlerle doldurur (yazılmakta olan metni ezmemek için yalnızca yüklemede/kayıtta)
function fillProfileForm() {
  const p = uiState.profile;
  if (!p) return;
  profAd.value = p.ad;
  profSoyad.value = p.soyad;
  profEmail.value = p.email;
  profEmail.readOnly = !p.epostaDegistirilebilir;
  profPass.value = '';
  profPassWrap.hidden = true;
}

// Dile bağlı kısımlar: maaş gösterimi ve ipucu metni
function renderProfileTexts() {
  const p = uiState.profile;
  if (!p) return;
  profMaas.value = p.maas === null || p.maas === undefined ? '—' : money.format(p.maas);
  const hint = i18n.t('profile.salaryHint') +
    (p.epostaDegistirilebilir ? '' : ' ' + i18n.t('profile.emailLocked'));
  profHint.textContent = hint;
}

function renderAll() {
  renderRecords(uiState.records);
  renderAlarm();
  renderVerifyInfo();
  renderAudit(uiState.audit);
  renderWho();
  renderProfileTexts();
}

async function loadRecords() {
  const res = await api('/api/kayitlar');

  if (res.status === 503) {
    uiState.records = [];
    uiState.verifyMs = null;
    uiState.unavailable = true;
    renderRecords([]);
    renderAlarm();
    renderVerifyInfo();
    return;
  }
  if (!res.ok) return;

  uiState.unavailable = false;
  uiState.records = await res.json();
  const ms = res.headers.get('X-Dogrulama-Suresi-Ms');
  uiState.verifyMs = ms !== null ? ms : null;

  renderRecords(uiState.records);
  renderAlarm();
  renderVerifyInfo();
}

async function loadAudit() {
  if (!isAdmin) return;
  const res = await api('/api/denetim');
  if (!res.ok) return;

  uiState.audit = await res.json();
  renderAudit(uiState.audit);
}

// Kendi hesabım: sunucu kimliği belirteçten bulur, başka hesap istenemez
async function loadMyProfile() {
  const res = await api('/api/profil');
  if (!res.ok) return;
  uiState.profile = await res.json();
  fillProfileForm();
  renderProfileTexts();
}

async function loadProfile() {
  const res = await api('/api/auth/me');
  if (!res.ok) return;
  const me = await res.json();
  const roles = me.roller || [];

  isAdmin = roles.includes('SistemYoneticisi');
  uiState.email = me.email;
  uiState.roles = roles;
  renderWho();

  // Yönetici sekmeleri ve kartları yalnızca yöneticiye görünür
  document.querySelectorAll('[data-admin-only]').forEach((btn) => {
    btn.hidden = !isAdmin;
  });
  auditCard.hidden = !isAdmin;
  showTab('kayitlar');
  show(true);

  await loadMyProfile();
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
    setMessage(errorBox,
      res.status === 401 ? i18n.t('err.GIRIS_HATALI') : i18n.t('login.error'),
      'error');
    return;
  }

  const data = await res.json();
  sessionStorage.setItem('token', data.token);
  await loadProfile();
});

// E-posta değişiyorsa parola alanı görünür
profEmail.addEventListener('input', () => {
  const p = uiState.profile;
  if (!p) return;
  const changed = profEmail.value.trim().toLowerCase() !== p.email.toLowerCase();
  profPassWrap.hidden = !changed;
  if (!changed) profPass.value = '';
});

profForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  const p = uiState.profile;
  if (!p) return;

  const emailNow = profEmail.value.trim();
  const emailChanged = emailNow.toLowerCase() !== p.email.toLowerCase();
  setMessage(profMsg, '', '');

  // Maaş, kimlik veya rol gönderilmez; sunucu zaten bunları kabul etmez
  const res = await api('/api/profil', {
    method: 'PUT',
    body: JSON.stringify({
      ad: profAd.value,
      soyad: profSoyad.value,
      email: emailNow,
      mevcutParola: emailChanged ? profPass.value : null
    })
  });
  profPass.value = '';

  if (res.status === 401) return;

  const body = await res.json().catch(() => ({}));

  if (res.ok) {
    if (body.yenidenGirisGerekli) {
      endSession(i18n.t('profile.relogin'), 'ok');
      return;
    }
    uiState.profile = body;
    fillProfileForm();
    renderProfileTexts();
    setMessage(profMsg, i18n.t('profile.saved'), 'ok');
    return;
  }

  const key = 'err.' + body.kod;
  const known = body.kod && i18n.t(key) !== key;
  setMessage(profMsg, known ? i18n.t(key) : i18n.t('profile.invalid'), 'error');
});

// Parola değiştirme: eski parola + yeni parola iki kez
pwForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  setMessage(pwMsg, '', '');

  const current = pwCurrent.value;
  const next = pwNew.value;
  const repeat = pwRepeat.value;

  // Hızlı kontrol: eşleşmiyorsa sunucuya hiç gitmez (sunucu yine de kendisi kontrol eder)
  if (next !== repeat) {
    pwNew.value = '';
    pwRepeat.value = '';
    setMessage(pwMsg, i18n.t('err.PAROLALAR_UYUSMUYOR'), 'error');
    return;
  }

  const res = await api('/api/profil/parola', {
    method: 'POST',
    body: JSON.stringify({ mevcutParola: current, yeniParola: next, yeniParolaTekrar: repeat })
  });

  // Parolalar ekranda kalmasın
  pwForm.reset();

  if (res.status === 401) return;

  const body = await res.json().catch(() => ({}));

  if (res.ok) {
    endSession(i18n.t('password.changed'), 'ok');
    return;
  }

  const key = 'err.' + body.kod;
  const known = body.kod && i18n.t(key) !== key;
  setMessage(pwMsg, known ? i18n.t(key) : i18n.t('profile.invalid'), 'error');
});

recordForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  const isEdit = editing !== null;
  setMessage(recordMsg, i18n.t(isEdit ? 'rec.updatingSealing' : 'rec.sealing'), '');

  const payload = {
    ad: recordForm.ad.value,
    departman: recordForm.departman.value,
    tutar: Number(recordForm.tutar.value)
  };
  if (isEdit) payload.surum = editing.surum;

  const res = await api(isEdit ? '/api/kayitlar/' + editing.id : '/api/kayitlar', {
    method: isEdit ? 'PUT' : 'POST',
    body: JSON.stringify(payload)
  });

  if (res.status === 201 || (isEdit && res.status === 200)) {
    stopEdit();
    setMessage(recordMsg, i18n.t(isEdit ? 'rec.updated' : 'rec.added'), 'ok');
    await loadRecords();
    await loadAudit();
    return;
  }

  if (res.status === 401) return;

  const body = await res.json().catch(() => ({}));
  if (res.status === 400) {
    setMessage(recordMsg, i18n.t('rec.invalid'), 'error');
  } else if (res.status === 404) {
    setMessage(recordMsg, i18n.t('rec.notFound'), 'error');
  } else if (res.status === 409 || res.status === 503) {
    setMessage(recordMsg, serverMessage(body, 'rec.conflict'), 'error');
    await loadRecords();
  } else if (res.status === 502) {
    setMessage(recordMsg, serverMessage(body, 'rec.sealFailed'), 'error');
  } else {
    setMessage(recordMsg, i18n.t('rec.failed'), 'error');
  }
});

cancelBtn.addEventListener('click', () => {
  stopEdit();
  setMessage(recordMsg, '', '');
});

logoutBtn.addEventListener('click', () => endSession(''));

// Sekme düğmeleri
document.querySelectorAll('[data-tab]').forEach((btn) => {
  btn.addEventListener('click', () => showTab(btn.dataset.tab));
});

// Dil düğmeleri: TR ve EN yan yana durur, tıklanan dil seçilir
document.querySelectorAll('[data-lang-set]').forEach((btn) => {
  btn.addEventListener('click', () => i18n.setLang(btn.dataset.langSet));
});

// Dil değişince dinamik metinler yeniden çizilir (statik metinleri i18n.js çevirir)
document.addEventListener('langchange', () => {
  updateFormTexts();
  renderAll();
});

i18n.applyStatic();
updateFormTexts();
showTab('kayitlar');

if (sessionStorage.getItem('token')) {
  loadProfile();
} else {
  show(false);
}