const loginView = document.getElementById('login-view');
const appView = document.getElementById('app-view');
const form = document.getElementById('login-form');
const errorBox = document.getElementById('error');
const whoEl = document.getElementById('who');
const rolesEl = document.getElementById('roles');
const logoutBtn = document.getElementById('logout');

function show(isLoggedIn) {
  loginView.hidden = isLoggedIn;
  appView.hidden = !isLoggedIn;
}

async function api(path, options = {}) {
  const token = sessionStorage.getItem('token');
  const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
  if (token) headers['Authorization'] = 'Bearer ' + token;
  return fetch(path, { ...options, headers });
}

async function loadProfile() {
  const res = await api('/api/auth/me');
  if (!res.ok) {
    sessionStorage.removeItem('token');
    show(false);
    return;
  }
  const me = await res.json();
  whoEl.textContent = me.email;
  rolesEl.textContent = (me.roller || []).join(', ');
  show(true);
}

form.addEventListener('submit', async (e) => {
  e.preventDefault();
  errorBox.textContent = '';

  const res = await api('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email: form.email.value, password: form.password.value })
  });
  form.password.value = '';

  if (!res.ok) {
    errorBox.textContent = res.status === 401 ? 'E-posta veya parola hatalı.' : 'Bir hata oluştu.';
    return;
  }

  const data = await res.json();
  sessionStorage.setItem('token', data.token);
  await loadProfile();
});

logoutBtn.addEventListener('click', () => {
  sessionStorage.removeItem('token');
  show(false);
});

if (sessionStorage.getItem('token')) {
  loadProfile();
} else {
  show(false);
}