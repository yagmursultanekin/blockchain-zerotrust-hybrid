(function () {
  // Sözlükler i18n/tr.js ve i18n/en.js dosyalarından gelir
  const DICT = window.I18N_DICT || {};

  const STORAGE_KEY = 'lang';
  let lang = 'tr';
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    if (saved === 'tr' || saved === 'en') lang = saved;
  } catch { /* depolama kapalıysa varsayılan dil */ }

  function t(key, vars) {
    let text = (DICT[lang] && DICT[lang][key]) ?? (DICT.tr && DICT.tr[key]) ?? key;
    if (vars) {
      for (const name of Object.keys(vars)) {
        text = text.replaceAll('{' + name + '}', String(vars[name]));
      }
    }
    return text;
  }

  function getLang() { return lang; }
  function locale() { return lang === 'en' ? 'en-US' : 'tr-TR'; }

  function applyStatic() {
    document.documentElement.lang = lang;
    document.title = t('app.title');
    document.querySelectorAll('[data-i18n]').forEach((el) => {
      el.textContent = t(el.dataset.i18n);
    });
    // TR | EN düğmeleri yan yana kalır, seçili olan vurgulanır
    document.querySelectorAll('[data-lang-set]').forEach((btn) => {
      btn.setAttribute('aria-pressed', String(btn.dataset.langSet === lang));
    });
  }

  function setLang(next) {
    if (next !== 'tr' && next !== 'en') return;
    if (next === lang) return;
    lang = next;
    try { localStorage.setItem(STORAGE_KEY, lang); } catch { /* yoksay */ }
    applyStatic();
    document.dispatchEvent(new CustomEvent('langchange'));
  }

  window.i18n = { t, getLang, locale, setLang, applyStatic };
})();