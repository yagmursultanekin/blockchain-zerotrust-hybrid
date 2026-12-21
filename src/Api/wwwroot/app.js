const loginView = document.getElementById('login-view');
const appView = document.getElementById('app-view');
const loginForm = document.getElementById('login-form');
const errorBox = document.getElementById('error');
const whoEl = document.getElementById('who');
const rolesEl = document.getElementById('roles');
const logoutBtn = document.getElementById('logout');
const auditBody = document.getElementById('audit-body');
const auditEmpty = document.getElementById('audit-empty');
const mineBody = document.getElementById('mine-body');

// Çalışanın güvenlik uyarısı
const bannerEl = document.getElementById('security-banner');
const bannerClose = document.getElementById('banner-close');
const bannerGo = document.getElementById('banner-go');

// Profil kartı
const profForm = document.getElementById('profile-form');
const profAd = document.getElementById('p-ad');
const profSoyad = document.getElementById('p-soyad');
const profEmail = document.getElementById('p-email');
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

// Para birimi seçili dile göre biçimlenir (diğer dosyalar da kullanır)
const money = {
  format: (value) =>
    new Intl.NumberFormat(i18n.locale(), { style: 'currency', currency: 'TRY' }).format(value)
};

const EVENT_CLASSES = {
  MUHURLEME: 'status ok',
  KAYIT_GUNCELLENDI: 'status ok',
  MANIPULASYON_ALARMI: 'status bad',
  BUTUNLUK_YENIDEN_SAGLANDI: 'status pending',
  KRITIK_TALEP_ACILDI: 'status pending',
  KRITIK_ONAY_VERILDI: 'status ok',
  KRITIK_TALEP_ONAYLANDI: 'status ok',
  KRITIK_TALEP_UYGULANDI: 'status ok',
  KRITIK_PARAMETRE_ALARMI: 'status bad',
  KAYIT_SILINMIS: 'status bad'
};
const REFRESH_MS = 15000;

let isAdmin = false;
let refreshTimer = null;
let activeTab = 'kayitlarim';

// Dil değişince yeniden çizebilmek için son veriler burada tutulur
const uiState = {
  email: '',
  roles: [],
  mine: { status: 'empty', record: null },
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

function defaultTab() {
  return isAdmin ? 'talep' : 'kayitlarim';
}

// Sekme değiştirme: yalnızca seçilen panel görünür. Rolüne ait olmayan sekme açılmaz.
function showTab(name) {
  const btn = document.querySelector('[data-tab="' + name + '"]');
  if (!btn || btn.hidden) name = defaultTab();
  activeTab = name;
  document.querySelectorAll('[data-tab]').forEach((b) => {
    b.setAttribute('aria-selected', String(b.dataset.tab === name));
  });
  document.querySelectorAll('.tab-panel').forEach((panel) => {
    panel.hidden = panel.id !== 'panel-' + name;
  });
}

function startAutoRefresh() {
  stopAutoRefresh();
  refreshTimer = setInterval(async () => {
    await loadMine();
    await loadAudit();
  }, REFRESH_MS);
}

function stopAutoRefresh() {
  if (refreshTimer) {
    clearInterval(refreshTimer);
    refreshTimer = null;
  }
}

function endSession(message, kind = 'error') {
  stopAutoRefresh();
  sessionStorage.removeItem('token');
  sessionStorage.removeItem('bannerKapali');

  // Başka biri girerse önceki oturumun verisi sayfada kalmasın
  uiState.profile = null;
  uiState.mine = { status: 'empty', record: null };
  uiState.audit = [];
  mineBody.replaceChildren();
  auditBody.replaceChildren();
  profForm.reset();
  pwForm.reset();
  profPassWrap.hidden = true;
  bannerEl.hidden = true;
  setMessage(profMsg, '', '');
  setMessage(pwMsg, '', '');
  isAdmin = false;

  document.dispatchEvent(new CustomEvent('sessionend'));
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

// ---------- Çalışan: Kayıtlarım ----------

function recordItem(label, value) {
  const div = document.createElement('div');
  const dt = document.createElement('dt');
  dt.textContent = label;
  const dd = document.createElement('dd');
  if (value instanceof Node) dd.append(value);
  else dd.textContent = value;
  div.append(dt, dd);
  return div;
}

function renderMine() {
  mineBody.replaceChildren();
  const m = uiState.mine;

  if (m.status === 'ok' && m.record) {
    const k = m.record;
    const badge = document.createElement('span');
    badge.className = 'status ok';
    badge.textContent = i18n.t('mine.verified');
    badge.title = i18n.t('mine.verifiedTitle');

    const grid = document.createElement('dl');
    grid.className = 'record-grid';
    grid.append(
      recordItem(i18n.t('mine.name'), k.ad),
      recordItem(i18n.t('mine.dept'), k.departman),
      recordItem(i18n.t('mine.salary'), money.format(k.tutar)),
      recordItem(i18n.t('mine.updated'), new Date(k.guncellemeTarihiUtc).toLocaleString(i18n.locale())),
      recordItem(i18n.t('mine.status'), badge)
    );
    mineBody.append(grid);
    return;
  }

  const p = document.createElement('p');
  if (m.status === 'secure') {
    // Çalışanı korkutmamak için teknik ayrıntı gösterilmez
    p.className = 'security-note';
    p.setAttribute('role', 'alert');
    p.textContent = i18n.t('mine.securityProblem');
  } else {
    p.className = 'muted';
    p.textContent = i18n.t(m.status === 'unavailable' ? 'mine.unavailable' : 'mine.empty');
  }
  mineBody.append(p);
}

async function loadMine() {
  if (isAdmin) return;
  const res = await api('/api/kayitlar');

  if (res.status === 503) {
    uiState.mine = { status: 'unavailable', record: null };
    renderMine();
    return;
  }
  if (!res.ok) return;

  // Sunucu yalnızca bu çalışanın kaydını döndürür
  const items = await res.json();
  if (items.length === 0) {
    uiState.mine = { status: 'empty', record: null };
  } else if (items.some((k) => k.durum !== 'Dogrulandi')) {
    uiState.mine = { status: 'secure', record: null };
  } else {
    uiState.mine = { status: 'ok', record: items[0] };
  }
  renderMine();
}

// ---------- Yönetici: Denetim İzi ----------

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

async function loadAudit() {
  if (!isAdmin) return;
  const res = await api('/api/denetim');
  if (!res.ok) return;

  uiState.audit = await res.json();
  renderAudit(uiState.audit);
}

// ---------- Üst çubuk ve profil ----------

function renderWho() {
  whoEl.textContent = uiState.email;
  rolesEl.textContent = uiState.roles.map(roleName).join(', ');
}

// Çalışan geçici e-posta ve parolasını değiştirene kadar uyarılır; çarpı ile kapatılabilir
function renderBanner() {
  const p = uiState.profile;
  const closed = sessionStorage.getItem('bannerKapali') === '1';
  bannerEl.hidden = !(p && p.guvenlikUyarisiGerekli && !closed);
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

function renderProfileTexts() {
  const p = uiState.profile;
  if (!p) return;
  profHint.textContent = i18n.t(p.epostaDegistirilebilir ? 'profile.emailHint' : 'profile.emailLocked');
}

function renderAll() {
  renderMine();
  renderAudit(uiState.audit);
  renderWho();
  renderProfileTexts();
  bannerClose.setAttribute('aria-label', i18n.t('banner.close'));
}

// Kendi hesabım: sunucu kimliği belirteçten bulur, başka hesap istenemez
async function loadMyProfile() {
  const res = await api('/api/profil');
  if (!res.ok) return;
  uiState.profile = await res.json();
  fillProfileForm();
  renderProfileTexts();
  renderBanner();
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

  // Rolüne ait sekmeler görünür: yönetici (talep, denetim, bildirim, profil), çalışan (kayıtlarım, profil)
  document.querySelectorAll('[data-for]').forEach((btn) => {
    btn.hidden = btn.dataset.for !== (isAdmin ? 'admin' : 'standard');
  });
  showTab(defaultTab());
  show(true);
  document.dispatchEvent(new CustomEvent('sessionstart'));

  await loadMyProfile();
  await loadMine();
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
    let key = 'login.error';
    if (res.status === 401) key = 'err.GIRIS_HATALI';
    else if (res.status === 403) key = 'err.HESAP_PASIF';
    setMessage(errorBox, i18n.t(key), 'error');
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
    renderBanner();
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

logoutBtn.addEventListener('click', () => endSession(''));

bannerClose.addEventListener('click', () => {
  sessionStorage.setItem('bannerKapali', '1');
  renderBanner();
});

bannerGo.addEventListener('click', () => showTab('profil'));

// Sekme düğmeleri
document.querySelectorAll('[data-tab]').forEach((btn) => {
  btn.addEventListener('click', () => showTab(btn.dataset.tab));
});

// Dil düğmeleri: TR ve EN yan yana durur, tıklanan dil seçilir
document.querySelectorAll('[data-lang-set]').forEach((btn) => {
  btn.addEventListener('click', () => i18n.setLang(btn.dataset.langSet));
});

// Dil değişince dinamik metinler yeniden çizilir (statik metinleri i18n.js çevirir)
document.addEventListener('langchange', renderAll);

i18n.applyStatic();
bannerClose.setAttribute('aria-label', i18n.t('banner.close'));

if (sessionStorage.getItem('token')) {
  loadProfile();
} else {
  show(false);
}