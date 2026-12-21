const tlpMsgEl = document.getElementById('talep-msg');
const tlpEmpForm = document.getElementById('emp-form');
const tlpEmpAd = document.getElementById('emp-ad');
const tlpEmpSoyad = document.getElementById('emp-soyad');
const tlpEmpEmail = document.getElementById('emp-email');
const tlpEmpPassword = document.getElementById('emp-password');
const tlpEmpDepartman = document.getElementById('emp-departman');
const tlpEmpMaas = document.getElementById('emp-maas');
const tlpEmployeesBody = document.getElementById('employees-body');
const tlpEmployeesEmpty = document.getElementById('employees-empty');
const tlpReqBody = document.getElementById('req-body');
const tlpReqEmpty = document.getElementById('req-empty');
const tlpBulkForm = document.getElementById('bulk-form');
const tlpBulkDepartman = document.getElementById('bulk-departman');

const TLP_REFRESH_MS = 8000;
const TLP_STATUS_CLASS = {
  Bekliyor: 'status pending',
  Onaylandi: 'status ok',
  Uygulandi: 'status ok'
};

let tlpEmployees = [];
let tlpRequests = [];
let tlpTimer = null;
let tlpAppliedCount = -1;

function tlpMsg(text, kind) {
  setMessage(tlpMsgEl, text, kind);
}

// Sunucunun hata koduna göre çevrilmiş mesaj; yoksa sunucu mesajı veya genel metin
function tlpError(body, fallbackKey) {
  const key = body.kod ? 'err.' + body.kod : null;
  if (key && i18n.t(key) !== key) return i18n.t(key);
  return serverMessage(body, fallbackKey);
}

function tlpTypeName(tur) {
  const key = 'talep.tur.' + tur;
  const text = i18n.t(key);
  return text === key ? tur : text;
}

function tlpDetail(t) {
  const vars = {
    ad: t.ad ?? '',
    soyad: t.soyad ?? '',
    departman: t.departman ?? '',
    maas: t.yeniMaas == null ? '' : money.format(t.yeniMaas),
    eski: t.eskiMaas == null ? '' : money.format(t.eskiMaas),
    yeni: t.yeniMaas == null ? '' : money.format(t.yeniMaas),
    n: t.etkilenenKayit ?? ''
  };
  const key = 'req.detail.' + t.tur;
  const text = i18n.t(key, vars);
  return text === key ? '' : text;
}

// ---------- Çalışanlar ----------

function tlpRenderEmployees() {
  tlpEmployeesBody.replaceChildren();
  tlpEmployeesEmpty.hidden = tlpEmployees.length > 0;

  for (const emp of tlpEmployees) {
    const tr = document.createElement('tr');

    const input = document.createElement('input');
    input.type = 'number';
    input.min = '0';
    input.step = '0.01';
    input.placeholder = i18n.t('req.newSalary');
    input.setAttribute('aria-label', i18n.t('req.newSalary'));

    const salaryBtn = document.createElement('button');
    salaryBtn.type = 'button';
    salaryBtn.className = 'small';
    salaryBtn.textContent = i18n.t('req.salaryRequest');
    salaryBtn.addEventListener('click', () => tlpSalaryRequest(emp, input));

    const removeBtn = document.createElement('button');
    removeBtn.type = 'button';
    removeBtn.className = 'secondary small';
    removeBtn.textContent = i18n.t('req.removeRequest');
    removeBtn.addEventListener('click', () => tlpRemoveRequest(emp));

    const wrap = document.createElement('div');
    wrap.className = 'row-actions';
    wrap.append(input, salaryBtn, removeBtn);

    const actions = document.createElement('td');
    actions.append(wrap);

    tr.append(
      cell(emp.ad),
      cell(emp.departman),
      cell(money.format(emp.maas), 'num'),
      actions
    );
    tlpEmployeesBody.append(tr);
  }
}

async function tlpLoadEmployees() {
  const res = await api('/api/kritik-islemler/calisanlar');
  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    tlpMsg(serverMessage(body, 'req.loadFailed'), 'error');
    return;
  }
  if (!res.ok) return;

  tlpEmployees = await res.json();
  tlpRenderEmployees();
}

// ---------- Talepler ----------

function tlpApproversCell(t) {
  const td = document.createElement('td');
  td.className = 'approvers';
  const strong = document.createElement('strong');
  strong.textContent = t.onaySayisi + ' / ' + t.gerekenOnay;
  td.append(strong);
  for (const email of t.onaylayanlar) {
    const small = document.createElement('small');
    small.textContent = email;
    td.append(small);
  }
  return td;
}

function tlpStatusCell(t) {
  const td = document.createElement('td');
  const badge = document.createElement('span');
  if (!t.parametreSaglam) {
    badge.className = 'status bad';
    badge.textContent = i18n.t('req.paramBroken');
    badge.title = i18n.t('req.paramBrokenTitle');
  } else {
    const durum = TLP_STATUS_CLASS[t.durum] ? t.durum : 'Bekliyor';
    badge.className = TLP_STATUS_CLASS[durum];
    badge.textContent = i18n.t('req.status.' + durum);
  }
  td.append(badge);
  return td;
}

function tlpActionCell(t) {
  const td = document.createElement('td');
  if (t.durum === 'Bekliyor' && t.parametreSaglam && !t.benOnayladim) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'small';
    btn.textContent = i18n.t('req.approve');
    btn.addEventListener('click', () => tlpApprove(t));
    td.append(btn);
  } else if (t.benOnayladim && t.durum === 'Bekliyor') {
    td.textContent = i18n.t('req.approvedByMe');
  }
  return td;
}

function tlpRenderRequests() {
  tlpReqBody.replaceChildren();
  tlpReqEmpty.hidden = tlpRequests.length > 0;

  for (const t of tlpRequests) {
    const tr = document.createElement('tr');
    tr.append(
      cell('#' + t.zincirTalepNo + ' ' + tlpTypeName(t.tur)),
      cell(tlpDetail(t)),
      cell(t.olusturan),
      tlpApproversCell(t),
      tlpStatusCell(t),
      tlpActionCell(t)
    );
    tlpReqBody.append(tr);
  }
}

async function tlpLoadRequests() {
  const res = await api('/api/kritik-islemler');
  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    tlpMsg(serverMessage(body, 'req.loadFailed'), 'error');
    return;
  }
  if (!res.ok) return;

  tlpRequests = await res.json();
  tlpRenderRequests();

  // Bir talep uygulandıysa (3 onay tamamlandı) çalışan listesi değişmiş olabilir
  const applied = tlpRequests.filter((t) => t.durum === 'Uygulandi').length;
  if (tlpAppliedCount !== -1 && applied > tlpAppliedCount) {
    await tlpLoadEmployees();
  }
  tlpAppliedCount = applied;
}

async function tlpLoadAll() {
  await tlpLoadEmployees();
  await tlpLoadRequests();
}

// Talep açma isteklerinin ortak sonucu
async function tlpAfterOpen(res) {
  if (res.status === 401) return false;
  const body = await res.json().catch(() => ({}));

  if (res.status === 201) {
    tlpMsg(i18n.t('req.opened'), 'ok');
    await tlpLoadAll();
    return true;
  }

  tlpMsg(tlpError(body, 'req.openFail'), 'error');
  return false;
}

async function tlpSalaryRequest(emp, input) {
  const value = Number(input.value);
  if (input.value === '' || Number.isNaN(value) || value < 0) {
    tlpMsg(i18n.t('req.invalid'), 'error');
    return;
  }

  tlpMsg(i18n.t('req.opening'), '');
  const res = await api('/api/kritik-islemler/maas-degistir', {
    method: 'POST',
    body: JSON.stringify({ kayitId: emp.kayitId, yeniMaas: value })
  });
  await tlpAfterOpen(res);
}

async function tlpRemoveRequest(emp) {
  if (!confirm(i18n.t('req.confirmRemove'))) return;

  tlpMsg(i18n.t('req.opening'), '');
  const res = await api('/api/kritik-islemler/calisan-cikar', {
    method: 'POST',
    body: JSON.stringify({ kayitId: emp.kayitId })
  });
  await tlpAfterOpen(res);
}

async function tlpApprove(t) {
  tlpMsg(i18n.t('req.approving'), '');
  const res = await api('/api/kritik-islemler/' + t.id + '/onayla', { method: 'POST' });
  const body = await res.json().catch(() => ({}));

  if (res.ok) {
    tlpMsg(i18n.t('req.approveDone', { n: body.onaySayisi, m: body.gerekenOnay }), 'ok');
  } else if (res.status !== 401) {
    tlpMsg(serverMessage(body, 'req.approveFail'), 'error');
  }
  await tlpLoadRequests();
  await loadAudit();
}

tlpEmpForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  tlpMsg(i18n.t('req.opening'), '');

  const res = await api('/api/kritik-islemler/calisan-ekle', {
    method: 'POST',
    body: JSON.stringify({
      ad: tlpEmpAd.value,
      soyad: tlpEmpSoyad.value,
      email: tlpEmpEmail.value,
      geciciParola: tlpEmpPassword.value,
      departman: tlpEmpDepartman.value,
      maas: Number(tlpEmpMaas.value)
    })
  });

  // Geçici parola ekranda kalmasın
  tlpEmpPassword.value = '';

  if (await tlpAfterOpen(res)) tlpEmpForm.reset();
});

tlpBulkForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  tlpMsg(i18n.t('req.opening'), '');

  const res = await api('/api/kritik-islemler/toplu-silme', {
    method: 'POST',
    body: JSON.stringify({ departman: tlpBulkDepartman.value })
  });

  if (await tlpAfterOpen(res)) tlpBulkForm.reset();
});

function tlpStop() {
  if (tlpTimer) {
    clearInterval(tlpTimer);
    tlpTimer = null;
  }
}

document.addEventListener('sessionstart', () => {
  if (!isAdmin) return;
  tlpAppliedCount = -1;
  tlpLoadAll();
  tlpStop();
  tlpTimer = setInterval(tlpLoadRequests, TLP_REFRESH_MS);
});

// Oturum kapanınca yöneticiye ait veriler sayfadan silinir
document.addEventListener('sessionend', () => {
  tlpStop();
  tlpEmployees = [];
  tlpRequests = [];
  tlpAppliedCount = -1;
  tlpEmployeesBody.replaceChildren();
  tlpReqBody.replaceChildren();
  tlpEmpForm.reset();
  tlpBulkForm.reset();
  tlpMsg('', '');
});

document.addEventListener('langchange', () => {
  tlpRenderEmployees();
  tlpRenderRequests();
});