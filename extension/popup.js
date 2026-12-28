(() => {
  'use strict';
  const i18n = (typeof window !== 'undefined' && window.NetoI18n) || (typeof globalThis !== 'undefined' && globalThis.NetoI18n);
  const STORAGE_LANG = i18n ? i18n.STORAGE_LANG : 'ui_language';
  let currentLang = i18n ? i18n.DEFAULT_LANG : 'pt-BR';
  let lastStatus = null;
  let customPairMsg = false;

  const $ = (id) => document.getElementById(id);
  const t = (key, vars) => (i18n ? i18n.t(currentLang, key, vars) : key);

  const dot = $('dot');
  const statusText = $('statusText');
  const remoteDetails = $('remoteDetails');
  const pairSection = $('pairSection');
  const showRepairBtn = $('showRepairBtn');
  const pairMsg = $('pairMsg');
  const tabsBox = $('tabsBox');
  const codeInput = $('codeInput');
  const langPtBtn = $('langPtBtn');
  const langEnBtn = $('langEnBtn');

  const optSkipAd = $('optSkipAd');
  const optSkipIntro = $('optSkipIntro');
  const optNextEpisode = $('optNextEpisode');
  const optStillWatching = $('optStillWatching');
  const optRemoteControl = $('optRemoteControl');

  let repairManuallyOpened = false;
  let reconnectTimers = [];

  function clearReconnectTimers() {
    for (const id of reconnectTimers) clearTimeout(id);
    reconnectTimers = [];
  }

  function scheduleReconnectRefresh() {
    clearReconnectTimers();
    reconnectTimers.push(setTimeout(refresh, 350));
    reconnectTimers.push(setTimeout(refresh, 1100));
  }

  function detectBrowserName() {
    if (navigator.brave) return 'Brave';
    if (navigator.userAgent.includes('Edg/')) return 'Edge';
    return 'Chrome';
  }

  function setText(id, key) {
    const el = $(id);
    if (el) el.textContent = t(key);
  }

  function applyStaticLanguage() {
    if (document.documentElement) {
      document.documentElement.lang = currentLang === 'en' ? 'en' : 'pt-BR';
    }
    if (langPtBtn) langPtBtn.classList.toggle('active', currentLang !== 'en');
    if (langEnBtn) langEnBtn.classList.toggle('active', currentLang === 'en');

    setText('secAutoSkip', 'secAutoSkip');
    setText('optSkipAdTitle', 'optSkipAdTitle');
    setText('optSkipAdSub', 'optSkipAdSub');
    setText('optSkipIntroTitle', 'optSkipIntroTitle');
    setText('optSkipIntroSub', 'optSkipIntroSub');
    setText('optNextEpTitle', 'optNextEpTitle');
    setText('optNextEpSub', 'optNextEpSub');
    setText('optStillWatchingTitle', 'optStillWatchingTitle');
    setText('optStillWatchingSub', 'optStillWatchingSub');
    setText('secRemote', 'secRemote');
    setText('optRemoteTitle', 'optRemoteTitle');
    setText('optRemoteSub', 'optRemoteSub');
    setText('pairBtn', 'pairBtn');
    setText('showRepairBtn', 'repairBtn');

    const remoteNote = $('remoteNote');
    if (remoteNote) remoteNote.innerHTML = t('remoteNoteHtml');
    if (codeInput) codeInput.placeholder = t('codePlaceholder');
    if (!customPairMsg && pairMsg) pairMsg.textContent = t('pairDefaultMsg');
  }

  function setLanguage(lang, persist = true) {
    currentLang = i18n ? i18n.normalizeLang(lang) : (lang === 'en' ? 'en' : 'pt-BR');
    customPairMsg = false;
    applyStaticLanguage();
    if (lastStatus) renderStatus(lastStatus);
    if (persist && chrome.storage && chrome.storage.local) {
      try { chrome.storage.local.set({ [STORAGE_LANG]: currentLang }); } catch {}
    }
  }

  if (langPtBtn) langPtBtn.addEventListener('click', () => setLanguage('pt-BR', true));
  if (langEnBtn) langEnBtn.addEventListener('click', () => setLanguage('en', true));

  function applyAutoSkipUi(autoSkip) {
    if (!autoSkip) return;
    optSkipAd.checked = !!autoSkip.autoSkipAd;
    optSkipIntro.checked = !!autoSkip.autoSkipIntro;
    optNextEpisode.checked = !!autoSkip.autoNextEpisode;
    optStillWatching.checked = !!autoSkip.autoStillWatching;
  }

  function saveAutoSkip() {
    chrome.runtime.sendMessage({
      type: 'popup_set_autoskip',
      autoSkip: {
        autoSkipAd: optSkipAd.checked,
        autoSkipIntro: optSkipIntro.checked,
        autoNextEpisode: optNextEpisode.checked,
        autoStillWatching: optStillWatching.checked
      }
    }, () => {
      void chrome.runtime.lastError;
    });
  }

  [optSkipAd, optSkipIntro, optNextEpisode, optStillWatching].forEach((el) => {
    el.addEventListener('change', saveAutoSkip);
  });

  function renderStatus(res) {
    lastStatus = res;
    const remoteOn = !!res.remoteControlEnabled;
    optRemoteControl.checked = remoteOn;

    if (!remoteOn) {
      clearReconnectTimers();
      repairManuallyOpened = false;
      customPairMsg = false;
      pairMsg.textContent = t('pairDefaultMsg');
      dot.className = 'dot ok';
      statusText.textContent = t('statusAutoSkipActive');
      remoteDetails.classList.add('hidden');
    } else {
      remoteDetails.classList.remove('hidden');
      dot.className = 'dot ' + (res.connected ? 'ok' : 'warn');
      statusText.textContent = res.connected
        ? t('statusConnected')
        : (res.paired ? t('statusPairedWaiting') : t('statusNeedsPairing'));

      if (res.paired && !repairManuallyOpened) {
        pairSection.classList.add('hidden');
        showRepairBtn.classList.remove('hidden');
      } else {
        pairSection.classList.remove('hidden');
        showRepairBtn.classList.add('hidden');
      }
    }

    applyAutoSkipUi(res.autoSkip);

    if (res.tabs && res.tabs.length > 0) {
      tabsBox.textContent = t('tabsDetectedPrefix') + res.tabs
        .map((tab) => `${tab.site} (${tab.playing ? t('tabPlaying') : t('tabPaused')})`)
        .join(', ');
    } else {
      tabsBox.textContent = t('tabsNone');
    }
  }

  function refresh() {
    chrome.runtime.sendMessage({ type: 'popup_status' }, (res) => {
      if (chrome.runtime.lastError || !res) return;
      renderStatus(res);
    });
  }

  optRemoteControl.addEventListener('change', () => {
    clearReconnectTimers();
    const enabled = optRemoteControl.checked;
    chrome.runtime.sendMessage({ type: 'popup_set_remote_control', enabled }, (res) => {
      if (chrome.runtime.lastError || !res) return;
      refresh();
      if (enabled && res.paired && !res.connected) {
        scheduleReconnectRefresh();
      }
    });
  });

  showRepairBtn.addEventListener('click', () => {
    repairManuallyOpened = true;
    pairSection.classList.remove('hidden');
    showRepairBtn.classList.add('hidden');
  });

  $('pairBtn').addEventListener('click', () => {
    const code = codeInput.value.replace(/\D/g, '');
    if (code.length !== 6) {
      customPairMsg = true;
      pairMsg.textContent = t('errCodeLength');
      return;
    }
    chrome.runtime.sendMessage({ type: 'popup_pair', code, browserName: detectBrowserName() }, (res) => {
      customPairMsg = true;
      if (chrome.runtime.lastError) {
        pairMsg.textContent = t('errExtComm');
        return;
      }
      if (res && res.ok) {
        pairMsg.textContent = t('pairSuccess');
        codeInput.value = '';
        repairManuallyOpened = false;
        if (optRemoteControl.checked) scheduleReconnectRefresh();
      } else if (res && res.errorCode === 'cancelled') {
        pairMsg.textContent = t('errPairCancelled');
      } else if (res && res.errorCode === 'server_unreachable') {
        pairMsg.textContent = t('errServerNotFound', { port: res.port || 47801 });
      } else if (res && res.errorCode === 'invalid_code' && currentLang === 'en') {
        pairMsg.textContent = t('errInvalidCode');
      } else {
        pairMsg.textContent = (res && res.error) || t('errPairFailed');
      }
    });
  });

  function init() {
    applyStaticLanguage();
    if (chrome.storage && chrome.storage.local) {
      try {
        chrome.storage.local.get([STORAGE_LANG], (d) => {
          if (!chrome.runtime.lastError && d && d[STORAGE_LANG]) {
            setLanguage(d[STORAGE_LANG], false);
          }
          refresh();
        });
        return;
      } catch {}
    }
    refresh();
  }

  init();
})();
