(() => {
  'use strict';

  const helper = window.NetoDomHelper;
  if (!helper) return;

  let selectorsConfig = null;
  let lastSnapshotJson = '';

  async function loadSelectors() {
    if (selectorsConfig) return selectorsConfig;
    try {
      const url = chrome.runtime.getURL('selectors.json');
      const res = await fetch(url);
      selectorsConfig = await res.json();
    } catch {
      selectorsConfig = { sites: {} };
    }
    return selectorsConfig;
  }

  async function reportState(force = false) {
    const cfg = await loadSelectors();
    const snap = helper.buildMediaSnapshot(document, location, cfg, window);
    if (!snap || (!snap.hasVideo && !snap.adSkipAvailable && !snap.stillWatchingVisible)) return;

    const json = JSON.stringify(snap);
    if (!force && json === lastSnapshotJson) return;
    lastSnapshotJson = json;

    try {
      chrome.runtime.sendMessage({ type: 'tab_state', snapshot: snap });
    } catch {
      // Service worker pode estar reiniciando
    }
  }

  let wakeJitterToggle = false;

  // Mantém os controles do player acordados sem mexer o cursor real do Windows nem roubar foco da janela
  function wakePlayerControls(targetBtn) {
    try {
      const video = helper.selectPrimaryVideo(document, location, window);
      const targets = new Set();
      if (targetBtn && targetBtn.isConnected) targets.add(targetBtn);
      if (video) {
        targets.add(video);
        let p = video.parentElement;
        for (let i = 0; i < 3 && p; i++, p = p.parentElement) {
          targets.add(p);
        }
      }
      if (document.body) targets.add(document.body);

      const refEl = (targetBtn && targetBtn.isConnected ? targetBtn : video) || document.documentElement;
      const rect = refEl && typeof refEl.getBoundingClientRect === 'function'
        ? refEl.getBoundingClientRect()
        : { left: 100, top: 100, width: 400, height: 240 };

      wakeJitterToggle = !wakeJitterToggle;
      const delta = wakeJitterToggle ? 2 : -2;
      const clientX = Math.max(10, Math.round(rect.left + rect.width * 0.5 + delta));
      const clientY = Math.max(10, Math.round(rect.top + rect.height * 0.5 + delta));
      const opts = { bubbles: true, cancelable: false, clientX, clientY, view: window };

      for (const el of targets) {
        try {
          if (typeof PointerEvent === 'function') {
            el.dispatchEvent(new PointerEvent('pointermove', { ...opts, pointerType: 'mouse', isPrimary: true }));
          }
          el.dispatchEvent(new MouseEvent('mousemove', opts));
        } catch {}
      }
    } catch {}
  }

  function smartClick(el) {
    if (!el) return;
    try {
      wakePlayerControls(el);
      const target = (el.tagName !== 'BUTTON' && typeof el.querySelector === 'function' && el.querySelector('button, [role="button"]')) || el;
      target.click();
      // Players React/Vilos (como Crunchyroll) às vezes dependem de eventos de ponteiro/mouse em divs clicáveis
      if (target.tagName !== 'BUTTON') {
        setTimeout(() => {
          if (!target.isConnected) return;
          if (!helper.isElementPresentForAutoSkip(target, window)) return;
          try {
            const opts = { bubbles: true, cancelable: true, view: window };
            if (typeof PointerEvent === 'function') {
              target.dispatchEvent(new PointerEvent('pointerdown', { ...opts, pointerType: 'mouse', isPrimary: true }));
            }
            target.dispatchEvent(new MouseEvent('mousedown', opts));
            if (typeof PointerEvent === 'function') {
              target.dispatchEvent(new PointerEvent('pointerup', { ...opts, pointerType: 'mouse', isPrimary: true }));
            }
            target.dispatchEvent(new MouseEvent('mouseup', opts));
            target.dispatchEvent(new MouseEvent('click', opts));
          } catch {}
        }, 120);
      }
    } catch {}
  }

  async function executeAction(action) {
    const cfg = await loadSelectors();
    const resolved = helper.resolveSite(document, location, cfg, window);
    if (!resolved) return { ok: false, message: 'Nenhum vídeo detectado neste site.' };

    const { siteKey, siteDef } = resolved;
    const video = helper.selectPrimaryVideo(document, location, window);

    // Consulta interna de coordenadas para skip_ad NUNCA deve disparar clique em outro botão
    if (action === 'get_skip_ad_rect') {
      const adBtn = helper.findVisibleButton(document, siteDef, 'skipAd', window);
      if (!adBtn) return { ok: false, visible: false, message: 'Botão de pular anúncio não está visível.' };
      const rect = helper.getElementCenter(adBtn);
      return { ok: !!rect, visible: !!rect, rect };
    }

    // Se houver aviso "Ainda está assistindo?", confirma ao chegar um comando real do usuário
    const stillBtn = helper.findVisibleButton(document, siteDef, 'stillWatching', window);
    if (stillBtn) {
      stillBtn.click();
      return { ok: true, message: 'Confirmado "Ainda está assistindo?"' };
    }

    if (action === 'play') {
      if (video && !video.paused) return { ok: true, message: 'Já está reproduzindo.' };
      if (video && siteDef.allowDirectCurrentTime !== false) {
        try { await video.play(); return { ok: true, message: `Reproduzindo (${siteKey})` }; } catch {}
      }
      const btn = helper.findVisibleButton(document, siteDef, 'play', window);
      if (btn) { btn.click(); return { ok: true, message: `Reproduzindo (${siteKey})` }; }
      if (video) { try { await video.play(); return { ok: true, message: `Reproduzindo (${siteKey})` }; } catch {} }
      return { ok: false, message: 'Não encontrei o botão Reproduzir.' };
    }

    if (action === 'pause') {
      if (video && video.paused) return { ok: true, message: 'Já está pausado.' };
      const btn = helper.findVisibleButton(document, siteDef, 'pause', window);
      if (btn && siteDef.allowDirectCurrentTime === false) {
        btn.click();
        return { ok: true, message: `Pausado (${siteKey})` };
      }
      if (video) {
        video.pause();
        return { ok: true, message: `Pausado (${siteKey})` };
      }
      if (btn) { btn.click(); return { ok: true, message: `Pausado (${siteKey})` }; }
      return { ok: false, message: 'Não encontrei o vídeo para pausar.' };
    }

    if (action === 'seek_back' || action === 'seek_forward') {
      const btnKey = action === 'seek_back' ? 'seekBack' : 'seekForward';
      const btn = helper.findVisibleButton(document, siteDef, btnKey, window);
      if (btn) {
        btn.click();
        return { ok: true, message: action === 'seek_back' ? 'Voltou 10 s' : 'Avançou 10 s' };
      }
      // Na Netflix NUNCA alterar video.currentTime diretamente (regra da seção 8)
      if (siteDef.allowDirectCurrentTime === false) {
        return {
          ok: true,
          needsServerKey: true,
          key: action === 'seek_back' ? 'left' : 'right',
          message: 'Solicitando tecla com verificação de foco na Netflix.'
        };
      }
      if (video && !isNaN(video.currentTime)) {
        const delta = action === 'seek_back' ? -10 : 10;
        video.currentTime = Math.max(0, video.currentTime + delta);
        return { ok: true, message: action === 'seek_back' ? 'Voltou 10 s' : 'Avançou 10 s' };
      }
      return { ok: false, message: 'Controle de avanço/retrocesso indisponível.' };
    }

    if (action === 'start_over') {
      if (siteDef.allowDirectCurrentTime !== false && video) {
        video.currentTime = 0;
        return { ok: true, message: 'Vídeo reiniciado.' };
      }
      return { ok: false, message: 'Recomeçar vídeo não suportado diretamente neste site.' };
    }

    if (action === 'next') {
      const btn = helper.findVisibleButton(document, siteDef, 'next', window);
      if (btn) { btn.click(); return { ok: true, message: 'Próximo episódio/vídeo.' }; }
      return { ok: false, message: 'Botão de próximo episódio não disponível nesta tela.' };
    }

    if (action === 'previous') {
      const btn = helper.findVisibleButton(document, siteDef, 'previous', window);
      if (btn) { btn.click(); return { ok: true, message: 'Episódio/vídeo anterior.' }; }
      return { ok: false, message: `Episódio anterior não disponível em ${siteKey}.` };
    }

    if (action === 'skip_intro') {
      const btn = helper.findAutoSkipButton(document, siteDef, 'skipIntro', window);
      if (btn) { smartClick(btn); return { ok: true, message: 'Abertura/resumo pulado!' }; }
      return { ok: false, message: 'Botão "Pular abertura" não está visível agora.' };
    }

    if (action === 'fullscreen') {
      return {
        ok: true,
        needsServerFullscreenKey: true,
        key: siteDef.fullscreenKey || 'f',
        message: 'Aba trazida para frente para tela cheia.'
      };
    }

    return { ok: false, message: `Ação desconhecida: ${action}` };
  }

  chrome.runtime.onMessage.addListener((msg, _sender, sendResponse) => {
    if (!msg || !msg.type) return;
    if (msg.type === 'query_state') {
      loadSelectors().then((cfg) => {
        const snap = helper.buildMediaSnapshot(document, location, cfg, window);
        sendResponse({ snapshot: snap });
      });
      return true;
    }
    if (msg.type === 'execute_action') {
      executeAction(msg.action).then((res) => {
        reportState(true);
        sendResponse(res);
      });
      return true;
    }
  });

  // === Pulo Automático (anúncios, abertura/resumo, próximo episódio e "Ainda está assistindo?") ===
  const i18n = window.NetoI18n;
  const STORAGE_AUTOSKIP = 'auto_skip_settings';
  const STORAGE_LANG = i18n ? i18n.STORAGE_LANG : 'ui_language';
  const DEFAULT_AUTOSKIP = {
    autoSkipAd: true,
    autoSkipIntro: true,
    autoNextEpisode: true,
    autoStillWatching: true
  };

  let uiLang = i18n ? i18n.DEFAULT_LANG : 'pt-BR';
  let autoSkipSettings = { ...DEFAULT_AUTOSKIP };
  const autoSkip = helper.createAutoSkipController({ countdownDelaySeconds: 5, missingGraceTicks: 2 });
  let countdownIntervalId = null;
  let countdownSiteDef = null;
  let lastCountdownTickAt = 0;
  let lastAutoCheckAt = 0;
  let mutationTimerId = null;
  let overlayEl = null;
  let toastTimeoutId = null;

  function tUi(key, vars) {
    return i18n ? i18n.t(uiLang, key, vars) : key;
  }

  function localizedBannerLabel(kind, fallbackLabel) {
    if (kind === 'intro') return tUi('bannerIntro');
    if (kind === 'next') return tUi('bannerNext');
    return fallbackLabel || tUi('bannerIntro');
  }

  function loadAutoSkipSettings() {
    try {
      chrome.storage.local.get([STORAGE_AUTOSKIP, STORAGE_LANG], (data) => {
        if (data && data[STORAGE_AUTOSKIP]) {
          autoSkipSettings = { ...DEFAULT_AUTOSKIP, ...data[STORAGE_AUTOSKIP] };
        }
        if (data && data[STORAGE_LANG]) {
          uiLang = i18n ? i18n.normalizeLang(data[STORAGE_LANG]) : data[STORAGE_LANG];
        }
      });
    } catch {
      // Contexto sem chrome.storage
    }
  }

  try {
    chrome.storage.onChanged.addListener((changes, areaName) => {
      if (areaName !== 'local') return;
      if (changes[STORAGE_LANG]) {
        uiLang = i18n ? i18n.normalizeLang(changes[STORAGE_LANG].newValue) : (changes[STORAGE_LANG].newValue || 'pt-BR');
        if (overlayEl) {
          const cancelBtn = overlayEl.querySelector('[data-nr-role="cancel"]');
          if (cancelBtn) cancelBtn.textContent = tUi('bannerCancel');
        }
      }
      if (changes[STORAGE_AUTOSKIP]) {
        autoSkipSettings = { ...DEFAULT_AUTOSKIP, ...(changes[STORAGE_AUTOSKIP].newValue || {}) };
        runAutoSkipCheck();
      }
    });
  } catch {
    // Contexto sem chrome.storage
  }

  function getOverlayHost() {
    return document.fullscreenElement || document.body || document.documentElement;
  }

  function ensureOverlayElement() {
    const host = getOverlayHost();
    if (!host) return null;

    if (!overlayEl) {
      overlayEl = document.createElement('div');
      overlayEl.id = 'netoremote-autoskip-banner';
      overlayEl.setAttribute('role', 'status');
      Object.assign(overlayEl.style, {
        position: 'fixed',
        top: '24px',
        right: '24px',
        zIndex: '2147483647',
        display: 'none',
        alignItems: 'center',
        gap: '12px',
        padding: '10px 14px',
        borderRadius: '12px',
        background: 'rgba(11, 14, 20, 0.92)',
        color: '#f8fafc',
        border: '1px solid rgba(148, 163, 184, 0.35)',
        boxShadow: '0 8px 24px rgba(0, 0, 0, 0.45)',
        fontFamily: '"Segoe UI", system-ui, sans-serif',
        fontSize: '14px',
        fontWeight: '600',
        backdropFilter: 'blur(8px)',
        pointerEvents: 'auto'
      });

      const labelSpan = document.createElement('span');
      labelSpan.dataset.nrRole = 'text';
      overlayEl.appendChild(labelSpan);

      const cancelBtn = document.createElement('button');
      cancelBtn.type = 'button';
      cancelBtn.dataset.nrRole = 'cancel';
      cancelBtn.textContent = tUi('bannerCancel');
      Object.assign(cancelBtn.style, {
        padding: '6px 12px',
        borderRadius: '8px',
        border: 'none',
        background: '#ef4444',
        color: '#ffffff',
        fontSize: '13px',
        fontWeight: '700',
        cursor: 'pointer'
      });
      cancelBtn.addEventListener('click', (ev) => {
        ev.preventDefault();
        ev.stopPropagation();
        cancelActiveCountdown();
      });
      overlayEl.appendChild(cancelBtn);
    }

    if (overlayEl.parentNode !== host) {
      host.appendChild(overlayEl);
    }
    return overlayEl;
  }

  function showCountdownBanner(kind, fallbackLabel, seconds) {
    clearTimeout(toastTimeoutId);
    const el = ensureOverlayElement();
    if (!el) return;
    const textEl = el.querySelector('[data-nr-role="text"]');
    const cancelBtn = el.querySelector('[data-nr-role="cancel"]');
    const label = localizedBannerLabel(kind, fallbackLabel);
    if (textEl) textEl.textContent = tUi('bannerIn', { label, seconds });
    if (cancelBtn) {
      cancelBtn.textContent = tUi('bannerCancel');
      cancelBtn.style.display = 'inline-block';
    }
    el.style.display = 'flex';
  }

  function hideBanner() {
    if (overlayEl) overlayEl.style.display = 'none';
  }

  function showQuickToast(text) {
    if (autoSkip.getActiveCountdown()) return;
    const el = ensureOverlayElement();
    if (!el) return;
    const textEl = el.querySelector('[data-nr-role="text"]');
    const cancelBtn = el.querySelector('[data-nr-role="cancel"]');
    if (textEl) textEl.textContent = text;
    if (cancelBtn) cancelBtn.style.display = 'none';
    el.style.display = 'flex';
    clearTimeout(toastTimeoutId);
    toastTimeoutId = setTimeout(() => {
      if (!autoSkip.getActiveCountdown()) hideBanner();
    }, 2200);
  }

  function stopCountdownTimer() {
    if (countdownIntervalId !== null) {
      clearInterval(countdownIntervalId);
      countdownIntervalId = null;
    }
    countdownSiteDef = null;
    lastCountdownTickAt = 0;
  }

  function cancelActiveCountdown() {
    if (autoSkip.cancelCountdown(location.href, Date.now())) {
      stopCountdownTimer();
      hideBanner();
    }
  }

  function advanceCountdownIfDue(forceNow = false) {
    const current = autoSkip.getActiveCountdown();
    if (!current || !countdownSiteDef) {
      stopCountdownTimer();
      hideBanner();
      return;
    }

    const now = Date.now();
    if (!forceNow && (now - lastCountdownTickAt) < 950) return;
    lastCountdownTickAt = now;

    const actionKey = current.kind === 'intro' ? 'skipIntro' : 'nextEpisodeCard';
    // Mantém os controles do player acordados a cada segundo para não sumir antes dos 5s (ex.: Crunchyroll ~4s)
    wakePlayerControls(current.btn);

    let liveBtn = helper.findAutoSkipButton(document, countdownSiteDef, actionKey, window);
    if (!liveBtn && current.btn && current.btn.isConnected && helper.isElementPresentForAutoSkip(current.btn, window)) {
      liveBtn = current.btn;
    }

    const step = autoSkip.tickCountdown(!!liveBtn, location.href, now);
    if (step.type === 'update_countdown') {
      showCountdownBanner(step.kind, step.label, step.seconds);
    } else if (step.type === 'wake_and_wait') {
      // Player escondeu temporariamente o botão: acorda de novo e segura a contagem
      wakePlayerControls(step.btn);
      showCountdownBanner(step.kind, step.label, step.seconds);
    } else if (step.type === 'execute_countdown') {
      stopCountdownTimer();
      hideBanner();
      const targetBtn = liveBtn || helper.findAutoSkipButton(document, countdownSiteDef, actionKey, window) || step.btn;
      try {
        smartClick(targetBtn);
        reportState(true);
      } catch {}
    } else if (step.type === 'hide_countdown') {
      stopCountdownTimer();
      hideBanner();
    }
  }

  function startCountdownTimer(siteDef) {
    stopCountdownTimer();
    countdownSiteDef = siteDef;
    lastCountdownTickAt = Date.now();
    const current = autoSkip.getActiveCountdown();
    if (current) wakePlayerControls(current.btn);
    // Checagem a cada 500ms baseada em relógio real (Date.now) + timeupdate evita atraso em janela sem foco
    countdownIntervalId = setInterval(() => advanceCountdownIfDue(false), 500);
  }

  function triggerAutoSkipAd(siteKey, adBtn) {
    if (siteKey !== 'youtube') {
      try { adBtn.click(); } catch {}
      setTimeout(() => {
        if (!helper.isElementVisible(adBtn, window)) {
          autoSkip.finishAdAttempt();
          showQuickToast(tUi('toastAdSkipped'));
          reportState(true);
          return;
        }
        chrome.runtime.sendMessage({ type: 'auto_skip_ad' }, (res) => {
          autoSkip.finishAdAttempt();
          if (res && res.ok) showQuickToast(tUi('toastAdSkipped'));
          reportState(true);
        });
      }, 300);
      return;
    }

    try {
      chrome.runtime.sendMessage({ type: 'auto_skip_ad' }, (res) => {
        autoSkip.finishAdAttempt();
        if (res && res.ok) showQuickToast(tUi('toastAdSkipped'));
        reportState(true);
      });
    } catch {
      autoSkip.finishAdAttempt();
    }
  }

  async function runAutoSkipCheck() {
    if (!autoSkipSettings.autoSkipAd && !autoSkipSettings.autoSkipIntro &&
        !autoSkipSettings.autoNextEpisode && !autoSkipSettings.autoStillWatching) {
      if (autoSkip.getActiveCountdown()) {
        stopCountdownTimer();
        hideBanner();
      }
      return;
    }

    const cfg = await loadSelectors();
    const isKnownSite = !!helper.detectSiteKey(location.hostname, cfg);
    // Saída rápida em sites comuns que não têm nenhum vídeo na página
    if (!isKnownSite && !document.querySelector('video')) {
      if (autoSkip.getActiveCountdown()) {
        stopCountdownTimer();
        hideBanner();
      }
      return;
    }

    const resolved = helper.resolveSite(document, location, cfg, window);
    if (!resolved) {
      if (autoSkip.getActiveCountdown()) {
        stopCountdownTimer();
        hideBanner();
      }
      return;
    }
    const { siteKey, siteDef } = resolved;

    const adBtn = autoSkipSettings.autoSkipAd ? helper.findVisibleButton(document, siteDef, 'skipAd', window) : null;
    const introBtn = autoSkipSettings.autoSkipIntro ? helper.findAutoSkipButton(document, siteDef, 'skipIntro', window) : null;
    const nextBtn = autoSkipSettings.autoNextEpisode ? helper.findAutoSkipButton(document, siteDef, 'nextEpisodeCard', window) : null;
    const stillWatchingBtn = autoSkipSettings.autoStillWatching ? helper.findVisibleButton(document, siteDef, 'stillWatching', window) : null;

    // Se um botão de pular/próximo apareceu esmaecido (ex.: janela sem foco), acorda os controles imediatamente
    if ((introBtn && !helper.isElementVisible(introBtn, window)) || (nextBtn && !helper.isElementVisible(nextBtn, window))) {
      wakePlayerControls(introBtn || nextBtn);
    }

    const actions = autoSkip.evaluate({
      settings: autoSkipSettings,
      siteKey,
      href: location.href,
      adBtn,
      introBtn,
      nextBtn,
      stillWatchingBtn,
      nowMs: Date.now()
    });

    for (const act of actions) {
      if (act.type === 'trigger_skip_ad') {
        triggerAutoSkipAd(act.siteKey, act.btn);
      } else if (act.type === 'trigger_still_watching') {
        try {
          act.btn.click();
          showQuickToast(tUi('toastStillWatching'));
          reportState(true);
        } catch {}
      } else if (act.type === 'start_countdown') {
        showCountdownBanner(act.kind, act.label, act.seconds);
        startCountdownTimer(siteDef);
      } else if (act.type === 'hide_countdown') {
        stopCountdownTimer();
        hideBanner();
      }
    }
  }

  document.addEventListener('keydown', (ev) => {
    if (ev.key === 'Escape' && autoSkip.getActiveCountdown()) {
      cancelActiveCountdown();
    }
  }, true);

  document.addEventListener('fullscreenchange', () => {
    if (overlayEl && overlayEl.style.display !== 'none') {
      ensureOverlayElement();
    }
  });

  function scheduleAutoSkipCheckFromActivity() {
    const now = Date.now();
    if (autoSkip.getActiveCountdown()) {
      advanceCountdownIfDue(false);
    }
    if ((now - lastAutoCheckAt) < 400) return;
    lastAutoCheckAt = now;
    runAutoSkipCheck();
  }

  // MutationObserver: reage imediatamente quando o botão de abertura/créditos entra no DOM (mesmo sem foco na janela)
  try {
    const mo = new MutationObserver(() => {
      if (mutationTimerId !== null) return;
      mutationTimerId = setTimeout(() => {
        mutationTimerId = null;
        if (!autoSkip.getActiveCountdown() && !document.querySelector('video')) return;
        scheduleAutoSkipCheckFromActivity();
      }, 220);
    });
    const observeRoot = document.body || document.documentElement;
    if (observeRoot) {
      mo.observe(observeRoot, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ['style', 'class', 'hidden', 'aria-hidden']
      });
    }
  } catch {
    // Ignora se o documento ainda não estiver pronto
  }

  // Atualiza estado periodicamente e em eventos de vídeo (timeupdate NÃO sofre pausa em janela sem foco!)
  loadAutoSkipSettings();
  setInterval(() => reportState(false), 3000);
  setInterval(() => {
    lastAutoCheckAt = Date.now();
    runAutoSkipCheck();
  }, 500);
  document.addEventListener('timeupdate', () => scheduleAutoSkipCheckFromActivity(), true);
  document.addEventListener('play', () => { reportState(true); scheduleAutoSkipCheckFromActivity(); }, true);
  document.addEventListener('pause', () => reportState(true), true);
  reportState(true);
})();
