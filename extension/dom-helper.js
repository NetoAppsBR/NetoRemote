// Funções puras de detecção de vídeo e botões nos sites de streaming.
// Compatível com content.js no navegador e com testes automatizados em Node.js.
(function (root) {
  'use strict';

  const FALLBACK_GENERIC_SITE = {
    fullscreenKey: 'f',
    allowDirectCurrentTime: true,
    selectors: {
      skipIntro: [
        "[data-testid='skipButton']",
        "[data-testid='skip-button']",
        "[data-testid='skip-intro-button']",
        "[data-testid*='skipIntro']",
        "[data-testid*='skip-intro']"
      ],
      skipAd: [
        "[data-testid*='skip-ad']",
        "button[class*='skip-ad']"
      ]
    },
    textFallbacks: {
      skipIntro: [
        'pular abertura',
        'pular intro',
        'pular introdução',
        'pular resumo',
        'pular encerramento',
        'pular créditos',
        'skip intro',
        'skip opening',
        'skip recap',
        'skip credits',
        'skip ending'
      ],
      skipAd: ['pular anúncio', 'pular anúncios', 'skip ad', 'skip ads'],
      next: ['próximo episódio', 'next episode'],
      nextEpisodeCard: ['próximo episódio', 'assistir próximo episódio', 'assistir ao próximo episódio', 'next episode'],
      stillWatching: ['continuar assistindo', 'continue watching']
    }
  };

  function detectSiteKey(hostname, selectorsConfig) {
    const host = (hostname || '').toLowerCase();
    const sites = (selectorsConfig && selectorsConfig.sites) || {};
    for (const [key, def] of Object.entries(sites)) {
      if ((def.hosts || []).some((h) => host === h || host.endsWith('.' + h))) {
        return key;
      }
    }
    return null;
  }

  function deriveGenericSiteKey(hostname) {
    const host = (hostname || '').toLowerCase().replace(/^www\./, '').trim();
    return host || 'web';
  }

  function hasAnyLargeVisibleVideo(doc, win) {
    if (!doc || typeof doc.querySelectorAll !== 'function') return false;
    const videos = Array.from(doc.querySelectorAll('video') || []);
    return videos.some((v) => {
      if (!isElementVisible(v, win)) return false;
      if (typeof v.getBoundingClientRect === 'function') {
        const r = v.getBoundingClientRect();
        if (r.width < 200 || r.height < 120) return false;
      }
      return !v.paused || (typeof v.duration === 'number' && !isNaN(v.duration) && v.duration > 5);
    });
  }

  function resolveSite(doc, locationObj, selectorsConfig, win) {
    const hostname = locationObj && locationObj.hostname;
    const knownKey = detectSiteKey(hostname, selectorsConfig);
    if (knownKey && selectorsConfig && selectorsConfig.sites && selectorsConfig.sites[knownKey]) {
      return { siteKey: knownKey, siteDef: selectorsConfig.sites[knownKey], isGeneric: false };
    }

    const video = selectPrimaryVideo(doc, locationObj, win);
    if (!video && !hasAnyLargeVisibleVideo(doc, win)) {
      return null;
    }

    const defaultDef = (selectorsConfig && selectorsConfig.defaultSite) || FALLBACK_GENERIC_SITE;
    return {
      siteKey: deriveGenericSiteKey(hostname),
      siteDef: defaultDef,
      isGeneric: true
    };
  }

  function isElementVisible(el, win) {
    if (!el) return false;
    const w = win || (typeof window !== 'undefined' ? window : null);
    if (w && typeof w.getComputedStyle === 'function') {
      const style = w.getComputedStyle(el);
      if (style && (style.display === 'none' || style.visibility === 'hidden' || parseFloat(style.opacity || '1') === 0)) {
        return false;
      }
    }
    if (typeof el.getBoundingClientRect === 'function') {
      const rect = el.getBoundingClientRect();
      if (rect.width <= 0 || rect.height <= 0) return false;
    } else if (typeof el.offsetWidth === 'number' && (el.offsetWidth <= 0 || el.offsetHeight <= 0)) {
      return false;
    }
    return !el.disabled && el.getAttribute?.('aria-hidden') !== 'true';
  }

  function isElementPresentForAutoSkip(el, win) {
    if (!el) return false;
    if (el.isConnected === false) return false;
    if (el.disabled || el.getAttribute?.('aria-hidden') === 'true') return false;
    const w = win || (typeof window !== 'undefined' ? window : null);
    if (w && typeof w.getComputedStyle === 'function') {
      const style = w.getComputedStyle(el);
      if (style && style.display === 'none') return false;
    }
    if (typeof el.getBoundingClientRect === 'function') {
      const rect = el.getBoundingClientRect();
      if (rect.width <= 0 || rect.height <= 0) return false;
    } else if (typeof el.offsetWidth === 'number' && (el.offsetWidth <= 0 || el.offsetHeight <= 0)) {
      return false;
    }
    return true;
  }

  function findButtonInRoot(rootNode, siteDef, actionKey, win, checkFn) {
    if (!rootNode || !siteDef || typeof rootNode.querySelectorAll !== 'function') return null;
    const cssList = (siteDef.selectors && siteDef.selectors[actionKey]) || [];
    for (const selector of cssList) {
      try {
        const nodes = rootNode.querySelectorAll(selector);
        for (const el of nodes) {
          if (checkFn(el, win)) return el;
        }
      } catch {
        // Ignora seletor inválido
      }
    }

    const texts = (siteDef.textFallbacks && siteDef.textFallbacks[actionKey]) || [];
    if (texts.length > 0) {
      const visibleTextOnly = actionKey === 'nextEpisodeCard';
      const maxLen = actionKey === 'skipIntro' ? 60 : 120;
      const matchesText = (el, strictSize) => {
        if (!checkFn(el, win)) return false;
        if (strictSize && typeof el.getBoundingClientRect === 'function') {
          const r = el.getBoundingClientRect();
          if (r.width > 420 || r.height > 140) return false;
        }
        // Para cartão de próximo episódio nos créditos, usa só texto visível escrito no botão
        // (evita disparar no ícone de "próximo" da barra de controles quando o usuário mexe o mouse)
        const rawText = visibleTextOnly
          ? (el.textContent || '')
          : ((el.textContent || '') + ' ' + (el.getAttribute?.('aria-label') || ''));
        const label = rawText.replace(/\s+/g, ' ').trim().toLowerCase();
        if (!label || label.length > maxLen) return false;
        return texts.some((t) => label.includes(t.toLowerCase()));
      };

      const candidates = rootNode.querySelectorAll('button, [role="button"]');
      for (const el of candidates) {
        if (matchesText(el, false)) return el;
      }

      // Alguns players (ex.: Crunchyroll Vilos e players HTML5 de anime) usam div[tabindex="0"] ou elementos com data-testid
      if (actionKey === 'skipIntro') {
        const extra = rootNode.querySelectorAll('[tabindex="0"], [data-testid*="skip"], [class*="skip"]');
        for (const el of extra) {
          if (matchesText(el, true)) return el;
        }
      }
    }

    return null;
  }

  function findVisibleButtonInRoot(rootNode, siteDef, actionKey, win) {
    return findButtonInRoot(rootNode, siteDef, actionKey, win, isElementVisible);
  }

  function findButtonWithShadow(doc, siteDef, actionKey, win, checkFn) {
    const direct = findButtonInRoot(doc, siteDef, actionKey, win, checkFn);
    if (direct) return direct;

    // Suporte a players dentro de Shadow DOM aberto
    if (doc && typeof doc.querySelectorAll === 'function') {
      try {
        const all = doc.querySelectorAll('*');
        for (const el of all) {
          if (el && el.shadowRoot) {
            const nested = findButtonInRoot(el.shadowRoot, siteDef, actionKey, win, checkFn);
            if (nested) return nested;
          }
        }
      } catch {
        // Ignora caso mock não suporte '*'
      }
    }

    return null;
  }

  function findVisibleButton(doc, siteDef, actionKey, win) {
    return findButtonWithShadow(doc, siteDef, actionKey, win, isElementVisible);
  }

  // Para auto-skip (abertura/créditos/próximo episódio): prioriza botão visível,
  // mas também detecta botão ainda montado na tela cujo overlay só esmaeceu (opacity: 0 / visibility: hidden)
  function findAutoSkipButton(doc, siteDef, actionKey, win) {
    const visible = findButtonWithShadow(doc, siteDef, actionKey, win, isElementVisible);
    if (visible) return visible;
    return findButtonWithShadow(doc, siteDef, actionKey, win, isElementPresentForAutoSkip);
  }

  function isLikelyHomepagePreview(video, locationObj) {
    if (!video) return true;
    const path = (locationObj && locationObj.pathname || '').toLowerCase();
    // Vídeos sem som ou volume zero em páginas iniciais/browse são prévias automáticas
    if (video.muted || video.volume === 0) return true;
    if (path === '/' || path === '/browse' || path === '/home') {
      const rect = typeof video.getBoundingClientRect === 'function' ? video.getBoundingClientRect() : null;
      if (rect && rect.width < 420) return true;
    }
    return false;
  }

  function selectPrimaryVideo(doc, locationObj, win) {
    if (!doc) return null;
    const videos = Array.from(doc.querySelectorAll('video'));
    if (!videos.length) return null;

    // Prioriza vídeo ativo com áudio real (ignorando prévias mudas)
    const playingWithAudio = videos.find((v) => !v.paused && !v.ended && !isLikelyHomepagePreview(v, locationObj) && isElementVisible(v, win));
    if (playingWithAudio) return playingWithAudio;

    // Filtra prévias automáticas mudas de páginas iniciais para não entrarem como vídeo ativo
    const nonPreviewVideos = videos.filter((v) => isElementVisible(v, win) && !isLikelyHomepagePreview(v, locationObj));
    if (nonPreviewVideos.length) {
      const longVideo = nonPreviewVideos.find((v) => (!isNaN(v.duration) ? v.duration > 5 : true));
      return longVideo || nonPreviewVideos[0];
    }

    return null;
  }

  function getElementCenter(el) {
    if (!el || typeof el.getBoundingClientRect !== 'function') return null;
    const r = el.getBoundingClientRect();
    if (r.width <= 0 || r.height <= 0) return null;
    return {
      x: Math.round(r.left + r.width / 2),
      y: Math.round(r.top + r.height / 2),
      width: Math.round(r.width),
      height: Math.round(r.height)
    };
  }

  function buildMediaSnapshot(doc, locationObj, selectorsConfig, win) {
    const resolved = resolveSite(doc, locationObj, selectorsConfig, win);
    if (!resolved) return null;

    const { siteKey, siteDef } = resolved;
    const video = selectPrimaryVideo(doc, locationObj, win);
    const hasAudio = !!(video && !video.muted && video.volume > 0);
    const playing = !!(video && !video.paused && !video.ended && hasAudio && !isLikelyHomepagePreview(video, locationObj));
    const adSkipBtn = findVisibleButton(doc, siteDef, 'skipAd', win);
    const stillWatchingBtn = findVisibleButton(doc, siteDef, 'stillWatching', win);

    return {
      site: siteKey,
      title: (doc.title || siteKey).trim(),
      hasVideo: !!video,
      playing,
      hasAudio,
      adSkipAvailable: !!adSkipBtn,
      stillWatchingVisible: !!stillWatchingBtn,
      allowDirectCurrentTime: siteDef.allowDirectCurrentTime !== false,
      fullscreenKey: siteDef.fullscreenKey || 'f'
    };
  }

  function createAutoSkipController(options) {
    const countdownDelaySeconds = Math.max(1, Number(options?.countdownDelaySeconds ?? options?.introDelaySeconds) || 5);
    const adCooldownMs = Math.max(1000, Number(options?.adCooldownMs) || 4000);
    const dismissTtlMs = Math.max(5000, Number(options?.dismissTtlMs ?? options?.introDismissTtlMs) || 90000);
    const missingGraceTicks = Math.max(0, Number(options?.missingGraceTicks ?? 2));

    const dismissedElements = typeof WeakSet !== 'undefined' ? new WeakSet() : null;
    const dismissedKeys = new Map();
    let lastAdAttemptMs = 0;
    let lastStillAttemptMs = 0;
    let adInFlight = false;
    let activeCountdown = null; // { kind: 'intro' | 'next', btn, key, remaining, label, missingTicks }

    function pruneDismissed(nowMs) {
      for (const [k, exp] of dismissedKeys.entries()) {
        if (exp <= nowMs) dismissedKeys.delete(k);
      }
    }

    function makeItemKey(kind, href, btn) {
      const text = ((btn?.textContent || '') + '|' + (btn?.getAttribute?.('aria-label') || '')).trim().toLowerCase();
      return `${kind}|${href || ''}|${text}`;
    }

    function isDismissed(kind, btn, href, nowMs) {
      pruneDismissed(nowMs);
      if (dismissedElements && btn && dismissedElements.has(btn)) return true;
      const key = makeItemKey(kind, href, btn);
      return dismissedKeys.has(key);
    }

    function dismissItem(kind, btn, href, nowMs) {
      if (dismissedElements && btn) dismissedElements.add(btn);
      const key = makeItemKey(kind, href, btn);
      dismissedKeys.set(key, nowMs + dismissTtlMs);
      activeCountdown = null;
    }

    function evaluate({ settings, siteKey, href, adBtn, introBtn, nextBtn, stillWatchingBtn, nowMs }) {
      const actions = [];
      const cfg = settings || {};

      // 1) Pular anúncio: imediato assim que o botão oficial aparecer
      if (cfg.autoSkipAd && adBtn && !adInFlight && (nowMs - lastAdAttemptMs) >= adCooldownMs) {
        lastAdAttemptMs = nowMs;
        adInFlight = true;
        actions.push({ type: 'trigger_skip_ad', siteKey, btn: adBtn });
      }

      // 2) Confirmar "Ainda está assistindo?": imediato quando aparecer
      if (cfg.autoStillWatching && stillWatchingBtn && (nowMs - lastStillAttemptMs) >= adCooldownMs) {
        lastStillAttemptMs = nowMs;
        actions.push({ type: 'trigger_still_watching', btn: stillWatchingBtn });
      }

      // 3) Pular abertura/resumo ou Próximo episódio: contagem regressiva de 5s com botão Cancelar
      const candidate =
        (cfg.autoSkipIntro && introBtn && !isDismissed('intro', introBtn, href, nowMs))
          ? { kind: 'intro', btn: introBtn, label: 'Pulando abertura' }
          : (cfg.autoNextEpisode && nextBtn && !isDismissed('next', nextBtn, href, nowMs))
            ? { kind: 'next', btn: nextBtn, label: 'Próximo episódio' }
            : null;

      if (activeCountdown) {
        const settingEnabled =
          (activeCountdown.kind === 'intro' && cfg.autoSkipIntro) ||
          (activeCountdown.kind === 'next' && cfg.autoNextEpisode);
        const liveCandidateBtn = activeCountdown.kind === 'intro' ? introBtn : nextBtn;
        if (!settingEnabled) {
          activeCountdown = null;
          actions.push({ type: 'hide_countdown' });
        } else if (liveCandidateBtn) {
          // Atualiza referência mais recente do botão e zera tolerância de sumiço
          activeCountdown.btn = liveCandidateBtn;
          activeCountdown.missingTicks = 0;
        }
      }

      if (!activeCountdown && candidate) {
        const key = makeItemKey(candidate.kind, href, candidate.btn);
        activeCountdown = {
          kind: candidate.kind,
          btn: candidate.btn,
          key,
          label: candidate.label,
          remaining: countdownDelaySeconds,
          missingTicks: 0
        };
        actions.push({
          type: 'start_countdown',
          kind: candidate.kind,
          btn: candidate.btn,
          label: candidate.label,
          seconds: countdownDelaySeconds
        });
      }

      return actions;
    }

    function finishAdAttempt() {
      adInFlight = false;
    }

    function tickCountdown(stillVisible, href, nowMs) {
      if (!activeCountdown) return { type: 'none' };
      if (!stillVisible) {
        activeCountdown.missingTicks = (activeCountdown.missingTicks || 0) + 1;
        // Dá tolerância curta para o player acordar quando o botão some por inatividade (~4s)
        if (activeCountdown.missingTicks > missingGraceTicks) {
          activeCountdown = null;
          return { type: 'hide_countdown' };
        }
        return {
          type: 'wake_and_wait',
          kind: activeCountdown.kind,
          btn: activeCountdown.btn,
          label: activeCountdown.label,
          seconds: activeCountdown.remaining
        };
      }
      activeCountdown.missingTicks = 0;
      activeCountdown.remaining -= 1;
      if (activeCountdown.remaining <= 0) {
        const { kind, btn, label } = activeCountdown;
        dismissItem(kind, btn, href, nowMs);
        return { type: 'execute_countdown', kind, btn, label };
      }
      return {
        type: 'update_countdown',
        kind: activeCountdown.kind,
        label: activeCountdown.label,
        seconds: activeCountdown.remaining
      };
    }

    function cancelCountdown(href, nowMs) {
      if (!activeCountdown) return false;
      dismissItem(activeCountdown.kind, activeCountdown.btn, href, nowMs);
      return true;
    }

    return {
      evaluate,
      finishAdAttempt,
      tickCountdown,
      cancelCountdown,
      getActiveCountdown: () => activeCountdown ? { ...activeCountdown } : null
    };
  }

  const api = {
    detectSiteKey,
    resolveSite,
    isElementVisible,
    isElementPresentForAutoSkip,
    findVisibleButton,
    findAutoSkipButton,
    isLikelyHomepagePreview,
    selectPrimaryVideo,
    getElementCenter,
    buildMediaSnapshot,
    createAutoSkipController
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  } else {
    root.NetoDomHelper = api;
  }
})(typeof globalThis !== 'undefined' ? globalThis : window);
