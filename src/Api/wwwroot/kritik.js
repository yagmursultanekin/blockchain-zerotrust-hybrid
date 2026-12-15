const kritikCard = document.getElementById('kritik-card');
const kritikForm = document.getElementById('kritik-form');
const kritikMsg = document.getElementById('kritik-msg');
const kritikBody = document.getElementById('kritik-body');
const kritikEmpty = document.getElementById('kritik-empty');

// Denetim izi etiketleri (app.js'teki tablolara yeni olaylar eklenir)
Object.assign(EVENT_LABELS, {
  KRITIK_TALEP_ACILDI: 'Kritik talep açıldı',
  KRITIK_ONAY_VERILDI: 'Yönetici onayı verildi',
  KRITIK_TALEP_ONAYLANDI: '3/4 onay tamamlandı'
});
Object.assign(EVENT_CLASSES, {
  KRITIK_TALEP_ACILDI: 'status pending',
  KRITIK_ONAY_VERILDI: 'status ok',
  KRITIK_TALEP_ONAYLANDI: 'status ok'
});

const TALEP_DURUM = {
  Bekliyor: { text: 'Onay bekliyor', cls: 'status pending' },
  Onaylandi: { text: 'Onaylandı', cls: 'status ok' },
  Uygulandi: { text: 'Uygulandı', cls: 'status ok' }
};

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
    badge.textContent = 'Parametre bütünlüğü bozulmuş';
    badge.title = 'SQL’deki talep parametresi zincirdeki mühürle uyuşmuyor; onay engellendi.';
  } else {
    const d = TALEP_DURUM[t.durum] || TALEP_DURUM.Bekliyor;
    badge.className = d.cls;
    badge.textContent = d.text;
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
    btn.textContent = 'Onayla';
    btn.addEventListener('click', () => approveTalep(t));
    td.append(btn);
  } else if (t.benOnayladim && t.durum === 'Bekliyor') {
    td.textContent = 'Onayınız alındı';
  }
  return td;
}

function renderTalepler(items) {
  kritikBody.replaceChildren();
  kritikEmpty.hidden = items.length > 0;

  for (const t of items) {
    const tr = document.createElement('tr');
    tr.append(
      cell('#' + t.zincirTalepNo + ' Toplu silme'),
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
    setMessage(kritikMsg, body.mesaj || 'Talepler okunamadı.', 'error');
    return;
  }
  if (!res.ok) return;

  renderTalepler(await res.json());
}

async function approveTalep(t) {
  setMessage(kritikMsg, 'Onay zincire gönderiliyor...', '');
  const res = await api('/api/kritik-islemler/' + t.id + '/onayla', { method: 'POST' });
  const body = await res.json().catch(() => ({}));

  if (res.ok) {
    setMessage(kritikMsg, 'Onayınız zincire işlendi (' + body.onaySayisi + '/' + body.gerekenOnay + ').', 'ok');
  } else if (res.status !== 401) {
    setMessage(kritikMsg, body.mesaj || 'Onay verilemedi.', 'error');
  }
  await loadKritik();
  await loadAudit();
}

kritikForm.addEventListener('submit', async (e) => {
  e.preventDefault();
  setMessage(kritikMsg, 'Talep zincirde açılıyor...', '');

  const res = await api('/api/kritik-islemler/toplu-silme', {
    method: 'POST',
    body: JSON.stringify({ departman: kritikForm.departman.value })
  });
  const body = await res.json().catch(() => ({}));

  if (res.status === 201) {
    kritikForm.reset();
    setMessage(kritikMsg,
      'Talep açıldı: ' + body.etkilenenKayit + ' kayıt etkilenecek. Üç yönetici onaylayana kadar hiçbir kayıt silinmez.',
      'ok');
  } else if (res.status !== 401) {
    setMessage(kritikMsg, body.mesaj || 'Talep açılamadı.', 'error');
  }
  await loadKritik();
  await loadAudit();
});

// Giris yapildiginda kart hemen dolsun
new MutationObserver(() => {
  if (!appView.hidden) loadKritik();
}).observe(appView, { attributes: true, attributeFilter: ['hidden'] });

// Onaylar zincirden okunur; baska yoneticilerin onaylari birkac saniyede gorunur
setInterval(() => {
  if (!appView.hidden) loadKritik();
}, 8000);