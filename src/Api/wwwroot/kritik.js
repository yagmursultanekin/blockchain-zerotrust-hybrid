const kritikCard = document.getElementById('kritik-card');
const kritikForm = document.getElementById('kritik-form');
const kritikMsg = document.getElementById('kritik-msg');
const kritikBody = document.getElementById('kritik-body');
const kritikEmpty = document.getElementById('kritik-empty');

// Bu bölümün çevirileri (i18n.js aynı sözlük nesnesini kullandığı için burada eklemek yeterli)
Object.assign(window.I18N_DICT.tr, {
  'event.KRITIK_TALEP_ACILDI': 'Kritik talep açıldı',
  'event.KRITIK_ONAY_VERILDI': 'Yönetici onayı verildi',
  'event.KRITIK_TALEP_ONAYLANDI': '3/4 onay tamamlandı',

  'kritik.bulkDelete': 'Toplu silme',
  'kritik.status.Bekliyor': 'Onay bekliyor',
  'kritik.status.Onaylandi': 'Onaylandı',
  'kritik.status.Uygulandi': 'Uygulandı',
  'kritik.paramBroken': 'Parametre bütünlüğü bozulmuş',
  'kritik.paramBrokenTitle': 'SQL’deki talep parametresi zincirdeki mühürle uyuşmuyor; onay engellendi.',
  'kritik.approve': 'Onayla',
  'kritik.approvedByMe': 'Onayınız alındı',
  'kritik.loadFailed': 'Talepler okunamadı.',
  'kritik.approving': 'Onay zincire gönderiliyor...',
  'kritik.approveDone': 'Onayınız zincire işlendi ({n}/{m}).',
  'kritik.approveFail': 'Onay verilemedi.',
  'kritik.opening': 'Talep zincirde açılıyor...',
  'kritik.opened': 'Talep açıldı: {n} kayıt etkilenecek. Üç yönetici onaylayana kadar hiçbir kayıt silinmez.',
  'kritik.openFail': 'Talep açılamadı.'
});

Object.assign(window.I18N_DICT.en, {
  'event.KRITIK_TALEP_ACILDI': 'Critical request opened',
  'event.KRITIK_ONAY_VERILDI': 'Administrator approval given',
  'event.KRITIK_TALEP_ONAYLANDI': '3-of-4 approval completed',

  'kritik.bulkDelete': 'Bulk deletion',
  'kritik.status.Bekliyor': 'Awaiting approval',
  'kritik.status.Onaylandi': 'Approved',
  'kritik.status.Uygulandi': 'Executed',
  'kritik.paramBroken': 'Parameter integrity broken',
  'kritik.paramBrokenTitle': 'The request parameter in SQL does not match the seal on the chain; approval is blocked.',
  'kritik.approve': 'Approve',
  'kritik.approvedByMe': 'Your approval was received',
  'kritik.loadFailed': 'Requests could not be read.',
  'kritik.approving': 'Sending approval to the chain...',
  'kritik.approveDone': 'Your approval was recorded on the chain ({n}/{m}).',
  'kritik.approveFail': 'Approval could not be given.',
  'kritik.opening': 'Opening the request on the chain...',
  'kritik.opened': 'Request opened: {n} record(s) will be affected. No record is deleted until three administrators approve.',
  'kritik.openFail': 'The request could not be opened.'
});

// Denetim izi rozet renkleri (app.js'teki tabloya yeni olaylar eklenir)
Object.assign(EVENT_CLASSES, {
  KRITIK_TALEP_ACILDI: 'status pending',
  KRITIK_ONAY_VERILDI: 'status ok',
  KRITIK_TALEP_ONAYLANDI: 'status ok'
});

const TALEP_DURUM_CLASS = {
  Bekliyor: 'status pending',
  Onaylandi: 'status ok',
  Uygulandi: 'status ok'
};

// Dil değişince tabloyu yeniden çizebilmek için son liste burada tutulur
let kritikItems = [];

function approversCell(t) {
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

function talepStatusCell(t) {
  const td = document.createElement('td');
  const badge = document.createElement('span');
  if (!t.parametreSaglam) {
    badge.className = 'status bad';
    badge.textContent = i18n.t('kritik.paramBroken');
    badge.title = i18n.t('kritik.paramBrokenTitle');
  } else {
    const durum = TALEP_DURUM_CLASS[t.durum] ? t.durum : 'Bekliyor';
    badge.className = TALEP_DURUM_CLASS[durum];
    badge.textContent = i18n.t('kritik.status.' + durum);
  }
  td.append(badge);
  return td;
}

function talepActionCell(t) {
  const td = document.createElement('td');
  if (t.durum === 'Bekliyor' && t.parametreSaglam && !t.benOnayladim) {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'small';
    btn.textContent = i18n.t('kritik.approve');
    btn.addEventListener('click', () => approveTalep(t));
    td.append(btn);
  } else if (t.benOnayladim && t.durum === 'Bekliyor') {
    td.textContent = i18n.t('kritik.approvedByMe');
  }
  return td;
}

function renderTalepler(items) {
  kritikBody.replaceChildren();
  kritikEmpty.hidden = items.length > 0;

  for (const t of items) {
    const tr = document.createElement('tr');
    tr.append(
      cell('#' + t.zincirTalepNo + ' ' + i18n.t('kritik.bulkDelete')),
      cell(t.departman),
      cell(String(t.etkilenenKayit), 'num'),
      cell(t.olusturan),
      approversCell(t),
      talepStatusCell(t),
      talepActionCell(t)
    );
    kritikBody.append(tr);
  }
}

async function loadKritik() {
  if (!isAdmin) {
    kritikCard.hidden = true;
    return;
  }
  kritikCard.hidden = false;

  const res = await api('/api/kritik-islemler');
  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    setMessage(kritikMsg, serverMessage(body, 'kritik.loadFailed'), 'error');
    return;
  }
  if (!res.ok) return;

  kritikItems = await res.json();
  renderTalepler(kritikItems);
}

async function approveTalep(t) {
  setMessage(kritikMsg, i18n.t('kritik.approving'), '');
  const res = await api('/api/kritik-islemler/' + t.id + '/onayla', { method: 'POST' });
  const body = await res.json().catch(() => ({}));

  if (res.ok) {
    setMessage(kritikMsg,
      i18n.t('kritik.approveDone', { n: body.onaySayisi, m: body.gerekenOnay }),
      'ok');
  } else if (res.status !== 401) {
    setMessage(kritikMsg, serverMessage(body, 'kritik.approveFail'), 'error');
  }
  await loadKritik();
  await loadAudit();
}

kritikForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  setMessage(kritikMsg, i18n.t('kritik.opening'), '');

  const res = await api('/api/kritik-islemler/toplu-silme', {
    method: 'POST',
    body: JSON.stringify({ departman: kritikForm.departman.value })
  });
  const body = await res.json().catch(() => ({}));

  if (res.status === 201) {
    kritikForm.reset();
    setMessage(kritikMsg, i18n.t('kritik.opened', { n: body.etkilenenKayit }), 'ok');
  } else if (res.status !== 401) {
    setMessage(kritikMsg, serverMessage(body, 'kritik.openFail'), 'error');
  }
  await loadKritik();
  await loadAudit();
});

// Dil değişince talep tablosu yeniden çizilir
document.addEventListener('langchange', () => {
  renderTalepler(kritikItems);
});

// Giris yapildiginda kart hemen dolsun
new MutationObserver(() => {
  if (!appView.hidden) loadKritik();
}).observe(appView, { attributes: true, attributeFilter: ['hidden'] });

// Onaylar zincirden okunur; baska yoneticilerin onaylari birkac saniyede gorunur
setInterval(() => {
  if (!appView.hidden) loadKritik();
}, 8000);