(() => {
  'use strict';

  const STORAGE_TOKEN = 'netoremote_token';
  const STORAGE_TAB = 'netoremote_last_tab';
  const STORAGE_SENS = 'netoremote_sens';
  const STORAGE_WAKELOCK = 'netoremote_wakelock';
  const STORAGE_AIRMOUSE_VISIBLE = 'netoremote_airmouse_visible';
  const STORAGE_AIRMOUSE_ASKED = 'netoremote_airmouse_asked';
  const SENTINEL = '\u200B'; // Caractere sentinela invisível para Backspace funcionar com campo vazio no iOS

  let ws = null;
  let isAuthed = false;
  let reconnectTimer = null;
  let heartbeatTimer = null;
  let lastPongAt = 0;
  let lastPingSentAt = 0;
  let wakeLock = null;
  let wakeLockEnabled = localStorage.getItem(STORAGE_WAKELOCK) !== '0';
  let airMouseVisible = localStorage.getItem(STORAGE_AIRMOUSE_VISIBLE) !== '0';
  let airMouseAsked = localStorage.getItem(STORAGE_AIRMOUSE_ASKED) === '1';
  const savedSens = localStorage.getItem(STORAGE_SENS);
  let sensitivity = parseFloat(!savedSens || savedSens === '1.4' ? '1.5' : savedSens);
  let activeMods = new Set();
  let airMouseActive = false;
  let airMouseHolding = false;
  let airMousePermitted = false;
  let airMouseRequestInFlight = false;
  let keyboardMode = 'live';
  let lastLiveValue = SENTINEL;
  let isComposing = false;
  const isIOS = /iPad|iPhone|iPod/.test(navigator.userAgent)
    || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

  const $ = (id) => document.getElementById(id);

  // Registrar Service Worker para abrir offline
  if ('serviceWorker' in navigator) {
    navigator.serviceWorker.register('/sw.js').catch(() => {});
  }

  function showToast(msg) {
    const el = $('toast');
    el.textContent = msg;
    el.classList.remove('hidden');
    clearTimeout(el._t);
    el._t = setTimeout(() => el.classList.add('hidden'), 2600);
  }

  function setStatus(state, text) {
    const dotClass = 'dot ' + (state === 'ok' ? 'dot-green' : state === 'warn' ? 'dot-yellow' : 'dot-red');
    const dot = $('statusDot');
    if (dot) dot.className = dotClass;
    const label = $('statusText');
    if (label) label.textContent = text;
    const mDot = $('mouseStatusDot');
    if (mDot) mDot.className = dotClass;
    const mLabel = $('mouseStatusText');
    if (mLabel) mLabel.textContent = text;
  }

  function showOfflineBanner(msg) {
    $('offlineMsg').textContent = msg;
    $('offlineBanner').classList.remove('hidden');
  }

  function hideOfflineBanner() {
    $('offlineBanner').classList.add('hidden');
  }

  // Envia apenas se conectado e autenticado (nunca enfileira comandos antigos)
  function send(obj) {
    if (!ws || ws.readyState !== WebSocket.OPEN || !isAuthed) return false;
    try {
      ws.send(JSON.stringify(obj));
      return true;
    } catch {
      return false;
    }
  }

  // ==================== WAKE LOCK ====================
  async function syncWakeLock() {
    $('btnWakeLockToggle').textContent = 'Manter tela ligada: ' + (wakeLockEnabled ? 'LIGADO' : 'DESLIGADO');
    if (!('wakeLock' in navigator)) return;
    if (!wakeLockEnabled || document.visibilityState !== 'visible') {
      if (wakeLock) {
        try { await wakeLock.release(); } catch {}
        wakeLock = null;
      }
      return;
    }
    try {
      wakeLock = await navigator.wakeLock.request('screen');
      wakeLock.addEventListener('release', () => { wakeLock = null; });
    } catch {
      // Pode falhar no Modo Pouca Energia do iOS
    }
  }

  // ==================== ABAS ====================
  function selectTab(tabName, fromUserClick = false) {
    const valid = ['mouse', 'keyboard', 'media', 'more'].includes(tabName) ? tabName : 'mouse';
    localStorage.setItem(STORAGE_TAB, valid);
    document.querySelectorAll('.tab-panel').forEach((p) => {
      p.classList.toggle('active', p.dataset.tab === valid);
    });
    document.querySelectorAll('.tab-btn').forEach((b) => {
      b.classList.toggle('active', b.dataset.tabTarget === valid);
    });
    $('app').classList.toggle('mode-mouse', valid === 'mouse' && !$('mainView').classList.contains('hidden'));

    if (valid !== 'mouse') {
      airMouseHolding = false;
      if (typeof setAirActive === 'function') setAirActive(false);
    }

    if (valid === 'keyboard') {
      // Foco síncrono dentro do toque na aba para o iPhone abrir o teclado de letras imediatamente
      if (fromUserClick) {
        if (keyboardMode === 'draft') {
          $('draftInput').focus();
        } else {
          resetLiveField(true);
        }
      }
    } else {
      $('liveInput')?.blur();
      $('draftInput')?.blur();
    }
  }

  document.querySelectorAll('.tab-btn').forEach((btn) => {
    btn.addEventListener('click', () => selectTab(btn.dataset.tabTarget, true));
  });

  // ==================== PAREAMENTO ====================
  function showPairingView(errorText = '') {
    $('pairingView').classList.remove('hidden');
    $('mainView').classList.add('hidden');
    $('tabbar').classList.add('hidden');
    $('app').classList.remove('mode-mouse');
    $('pairError').textContent = errorText;
    setStatus('warn', 'Sem pareamento');
  }

  function showMainView() {
    $('pairingView').classList.add('hidden');
    $('mainView').classList.remove('hidden');
    $('tabbar').classList.remove('hidden');
    selectTab(localStorage.getItem(STORAGE_TAB) || 'mouse');
  }

  $('pairSubmitBtn').addEventListener('click', async () => {
    const code = $('pairCodeInput').value.replace(/\D/g, '');
    const deviceName = $('deviceNameInput').value.trim() || 'iPhone';
    $('pairError').textContent = '';

    if (code.length !== 6) {
      $('pairError').textContent = 'Digite os 6 números do código exibido no PC.';
      return;
    }

    try {
      const res = await fetch('/api/pair', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code, deviceName })
      });
      const data = await res.json();
      if (!res.ok || !data.token) {
        $('pairError').textContent = data.error || 'Código inválido ou expirado.';
        return;
      }
      localStorage.setItem(STORAGE_TOKEN, data.token);
      $('pairCodeInput').value = '';
      showMainView();
      connectWs(true);
      showToast('Aparelho pareado com sucesso!');
    } catch {
      $('pairError').textContent = 'Não consegui falar com o PC. Ligue o Tailscale no iPhone e confira se o PC está ligado.';
    }
  });

  $('btnUnpair').addEventListener('click', () => {
    if (!confirm('Remover pareamento deste iPhone? Você precisará digitar um novo código depois.')) return;
    localStorage.removeItem(STORAGE_TOKEN);
    closeWs();
    showPairingView();
  });

  // ==================== WEBSOCKET + RECONEXÃO ====================
  function closeWs() {
    clearTimeout(reconnectTimer);
    clearInterval(heartbeatTimer);
    isAuthed = false;
    if (ws) {
      try { ws.onclose = null; ws.onerror = null; ws.onmessage = null; ws.close(); } catch {}
      ws = null;
    }
  }

  function scheduleReconnect(delayMs = 1500) {
    clearTimeout(reconnectTimer);
    reconnectTimer = setTimeout(() => connectWs(false), delayMs);
  }

  function connectWs(immediate) {
    const token = localStorage.getItem(STORAGE_TOKEN);
    if (!token) {
      showPairingView();
      return;
    }

    if (!navigator.onLine) {
      setStatus('err', 'Sem rede');
      showOfflineBanner('Sem internet no iPhone. Verifique o Wi-Fi/4G e ligue o Tailscale.');
      scheduleReconnect(3000);
      return;
    }

    closeWs();
    setStatus('warn', immediate ? 'Reconectando...' : 'Conectando...');

    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
    const url = `${proto}//${location.host}/ws/phone`;

    try {
      ws = new WebSocket(url);
    } catch {
      setStatus('err', 'Offline');
      showOfflineBanner('Ligue o Tailscale no iPhone ou verifique se o PC está ligado.');
      scheduleReconnect(2500);
      return;
    }

    const socket = ws;
    socket.onopen = () => {
      // Token vai SEMPRE na primeira mensagem, NUNCA na URL
      socket.send(JSON.stringify({ type: 'auth', token }));
      lastPongAt = Date.now();
      clearInterval(heartbeatTimer);
      heartbeatTimer = setInterval(() => {
        if (!ws || ws.readyState !== WebSocket.OPEN) return;
        if (Date.now() - lastPongAt > 16000) {
          // Conexão zumbi detectada
          connectWs(true);
          return;
        }
        lastPingSentAt = performance.now();
        send({ type: 'ping', ts: Date.now() });
      }, 6000);
    };

    socket.onmessage = (ev) => {
      let msg;
      try { msg = JSON.parse(ev.data); } catch { return; }

      if (msg.type === 'auth_ok') {
        isAuthed = true;
        lastPongAt = Date.now();
        hideOfflineBanner();
        setStatus('ok', 'Conectado');
        send({ type: 'status_request' });
        syncWakeLock();
        return;
      }

      if (msg.type === 'auth_fail') {
        localStorage.removeItem(STORAGE_TOKEN);
        closeWs();
        showPairingView(msg.error || 'Acesso revogado. Pareie novamente.');
        return;
      }

      if (msg.type === 'pong') {
        lastPongAt = Date.now();
        if (lastPingSentAt > 0) {
          const rtt = Math.round(performance.now() - lastPingSentAt);
          setStatus('ok', `Online ${rtt}ms`);
        }
        return;
      }

      if (msg.type === 'state') {
        applyServerState(msg);
        return;
      }

      if (msg.type === 'toast' && msg.message) {
        showToast(msg.message);
        return;
      }

      if (msg.type === 'clipboard_value') {
        if (navigator.clipboard && navigator.clipboard.writeText) {
          navigator.clipboard.writeText(msg.text || '')
            .then(() => showToast('Texto copiado do PC para o iPhone!'))
            .catch(() => prompt('Texto do PC (copie abaixo):', msg.text || ''));
        } else {
          prompt('Texto do PC (copie abaixo):', msg.text || '');
        }
        return;
      }

      if (msg.type === 'windows') {
        renderWindowsList(msg.items || []);
      }
    };

    socket.onclose = (ev) => {
      if (socket !== ws) return;
      isAuthed = false;
      clearInterval(heartbeatTimer);
      setStatus('err', 'Desconectado');
      if (ev.code === 4001) {
        localStorage.removeItem(STORAGE_TOKEN);
        showPairingView('Este aparelho foi desconectado. Pareie novamente.');
        return;
      }
      showOfflineBanner('Sem resposta do PC. Ligue o Tailscale no iPhone ou verifique se o PC está ligado.');
      scheduleReconnect(2000);
    };

    socket.onerror = () => {
      if (socket !== ws) return;
      setStatus('err', 'Falha');
    };
  }

  function applyServerState(s) {
    $('elevatedBanner').classList.toggle('hidden', !s.elevatedWindow);

    if (s.shutdownPending && s.shutdownSecondsRemaining > 0) {
      $('shutdownText').textContent = `${s.shutdownAction || 'Desligando'} o PC em ${s.shutdownSecondsRemaining}s...`;
      $('shutdownBanner').classList.remove('hidden');
    } else {
      $('shutdownBanner').classList.add('hidden');
    }

    if (typeof s.volume === 'number') {
      $('volumeRange').value = s.volume;
      $('volumeLabel').textContent = `${s.volume}%`;
    }
    if (typeof s.muted === 'boolean') {
      $('btnMute').textContent = s.muted ? '🔇 Mutado' : '🔊 Mudo';
      $('btnMute').classList.toggle('btn-active', s.muted);
    }

    if (s.nowPlayingTitle) {
      $('nowPlayingTitle').textContent = s.nowPlayingTitle;
      $('nowPlayingSub').textContent = s.nowPlayingSource || '';
    } else {
      $('nowPlayingTitle').textContent = 'Nada tocando agora';
      $('nowPlayingSub').textContent = 'Controles gerais do Windows';
    }

    $('btnSkipAd').classList.toggle('btn-primary', !!s.adSkipAvailable);

    if (Array.isArray(s.apps)) renderApps(s.apps);
    if (Array.isArray(s.macros)) renderMacros(s.macros);
  }

  $('statusBtn').addEventListener('click', () => connectWs(true));
  $('mouseStatusBtn')?.addEventListener('click', () => connectWs(true));
  $('retryBtn').addEventListener('click', () => connectWs(true));
  $('cancelShutdownBtn').addEventListener('click', () => send({ type: 'power_cancel' }));

  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') {
      syncWakeLock();
      if (!ws || ws.readyState !== WebSocket.OPEN) connectWs(true);
      else send({ type: 'ping', ts: Date.now() });
    } else {
      airMouseHolding = false;
      if (typeof setAirActive === 'function') setAirActive(false);
    }
  });
  window.addEventListener('pageshow', (ev) => {
    if (ev.persisted || !ws || ws.readyState !== WebSocket.OPEN) connectWs(true);
  });
  window.addEventListener('online', () => connectWs(true));

  // ==================== TOUCHPAD (MOUSE) ====================
  const pad = $('touchpad');
  const scrollStrip = $('scrollStrip');
  const scrollThumb = $('scrollThumb');
  const SCROLL_STRIP_WIDTH = 46;
  let scrollVisualOffset = 0;
  $('sensRange').value = String(sensitivity);
  $('sensVal').textContent = sensitivity.toFixed(1);
  $('sensRange').addEventListener('input', (e) => {
    sensitivity = parseFloat(e.target.value);
    $('sensVal').textContent = sensitivity.toFixed(1);
    localStorage.setItem(STORAGE_SENS, String(sensitivity));
  });

  let pendingDx = 0;
  let pendingDy = 0;
  let pendingScrollY = 0;
  let rafScheduled = false;

  function scheduleFlush() {
    if (rafScheduled) return;
    rafScheduled = true;
    requestAnimationFrame(() => {
      rafScheduled = false;
      if (Math.abs(pendingDx) >= 1 || Math.abs(pendingDy) >= 1) {
        const dx = Math.trunc(pendingDx);
        const dy = Math.trunc(pendingDy);
        pendingDx -= dx;
        pendingDy -= dy;
        send({ type: 'mouse_move', dx, dy });
      }
      if (Math.abs(pendingScrollY) >= 1) {
        const sy = Math.trunc(pendingScrollY);
        pendingScrollY -= sy;
        send({ type: 'mouse_scroll', dy: sy });
      }
    });
  }

  let touchState = {
    count: 0,
    startTime: 0,
    moved: false,
    lastX: 0,
    lastY: 0,
    lastTwoY: 0,
    lastTapAt: 0,
    dragging: false,
    edgeScroll: false
  };

  function setEdgeScrollVisual(active) {
    if (scrollStrip) scrollStrip.classList.toggle('active', active);
    if (!active) {
      scrollVisualOffset = 0;
      if (scrollThumb) scrollThumb.style.setProperty('--scroll-offset', '0px');
    }
  }

  pad.addEventListener('touchstart', (e) => {
    e.preventDefault();
    if (e.touches.length > 2) return; // Sem gestos de 3 dedos

    const now = Date.now();
    touchState.count = e.touches.length;
    touchState.startTime = now;
    touchState.moved = false;

    if (e.touches.length === 1) {
      touchState.lastX = e.touches[0].clientX;
      touchState.lastY = e.touches[0].clientY;

      const rect = pad.getBoundingClientRect();
      const inScrollStrip = touchState.lastX >= (rect.right - SCROLL_STRIP_WIDTH);
      touchState.edgeScroll = inScrollStrip;
      setEdgeScrollVisual(inScrollStrip);

      // Toque duplo e segurar = arrastar (apenas fora da faixa de scroll)
      if (!inScrollStrip && (now - touchState.lastTapAt < 280)) {
        touchState.dragging = true;
        send({ type: 'mouse_button', button: 'left', action: 'down' });
      }
    } else if (e.touches.length === 2) {
      touchState.edgeScroll = false;
      setEdgeScrollVisual(false);
      touchState.lastTwoY = (e.touches[0].clientY + e.touches[1].clientY) / 2;
    }
  }, { passive: false });

  pad.addEventListener('touchmove', (e) => {
    e.preventDefault();
    if (e.touches.length === 1 && touchState.count === 1) {
      const x = e.touches[0].clientX;
      const y = e.touches[0].clientY;
      const rawDx = x - touchState.lastX;
      const rawDy = y - touchState.lastY;
      touchState.lastX = x;
      touchState.lastY = y;

      if (touchState.edgeScroll) {
        if (Math.abs(rawDy) > 1.5) touchState.moved = true;
        pendingScrollY += rawDy * 4.5;
        scrollVisualOffset = Math.max(-34, Math.min(34, scrollVisualOffset + rawDy * 0.45));
        if (scrollThumb) scrollThumb.style.setProperty('--scroll-offset', `${scrollVisualOffset.toFixed(1)}px`);
        scheduleFlush();
        return;
      }

      if (Math.abs(rawDx) > 1.5 || Math.abs(rawDy) > 1.5) touchState.moved = true;

      // Aceleração suave baseada na velocidade
      const speed = Math.hypot(rawDx, rawDy);
      const accel = 1 + Math.min(speed / 18, 1.35);
      pendingDx += rawDx * sensitivity * accel;
      pendingDy += rawDy * sensitivity * accel;
      scheduleFlush();
    } else if (e.touches.length === 2) {
      const avgY = (e.touches[0].clientY + e.touches[1].clientY) / 2;
      const deltaY = avgY - touchState.lastTwoY;
      touchState.lastTwoY = avgY;
      if (Math.abs(deltaY) > 1.5) touchState.moved = true;
      pendingScrollY += deltaY * 6;
      scheduleFlush();
    }
  }, { passive: false });

  pad.addEventListener('touchend', (e) => {
    e.preventDefault();
    const duration = Date.now() - touchState.startTime;

    if (touchState.edgeScroll && e.touches.length === 0) {
      touchState.edgeScroll = false;
      setEdgeScrollVisual(false);
      return;
    }

    if (touchState.dragging && e.touches.length === 0) {
      touchState.dragging = false;
      send({ type: 'mouse_button', button: 'left', action: 'up' });
      return;
    }

    if (!touchState.moved && duration < 240 && e.touches.length === 0) {
      if (touchState.count === 1) {
        send({ type: 'mouse_click', button: 'left' });
        touchState.lastTapAt = Date.now();
      } else if (touchState.count === 2) {
        send({ type: 'mouse_click', button: 'right' });
      }
    }
  }, { passive: false });

  pad.addEventListener('touchcancel', (e) => {
    e.preventDefault();
    if (touchState.edgeScroll) {
      touchState.edgeScroll = false;
      setEdgeScrollVisual(false);
    }
    if (touchState.dragging) {
      touchState.dragging = false;
      send({ type: 'mouse_button', button: 'left', action: 'up' });
    }
  }, { passive: false });

  $('btnLeftClick').addEventListener('click', () => send({ type: 'mouse_click', button: 'left' }));
  $('btnRightClick').addEventListener('click', () => send({ type: 'mouse_click', button: 'right' }));

  // ==================== AIR MOUSE (MODO GATILHO) ====================
  const airBtn = $('btnAirMouseHold');
  const touchpadShell = $('touchpadShell');
  const airToggleBtn = $('btnAirMouseToggle');
  const needsMotionPerm = () =>
    typeof DeviceMotionEvent !== 'undefined' && typeof DeviceMotionEvent.requestPermission === 'function';

  function setAirActive(active) {
    const next = Boolean(active && airMouseVisible);
    airMouseActive = next;
    airBtn.classList.toggle('active', next);
    touchpadShell?.classList.toggle('air-active', next);
  }

  function syncAirMouseUi() {
    if (airToggleBtn) {
      airToggleBtn.textContent = 'Movimento do celular no touchpad: ' + (airMouseVisible ? 'LIGADO' : 'DESLIGADO');
    }
    airBtn.classList.toggle('hidden', !airMouseVisible);
    if (!airMouseVisible) {
      airMouseHolding = false;
      setAirActive(false);
    }
  }

  async function ensureAirMousePermission(activateIfHolding) {
    if (!needsMotionPerm()) {
      airMousePermitted = true;
      airMouseAsked = true;
      localStorage.setItem(STORAGE_AIRMOUSE_ASKED, '1');
      if (activateIfHolding && airMouseHolding) setAirActive(true);
      return true;
    }
    if (airMouseRequestInFlight) return false;
    airMouseRequestInFlight = true;
    try {
      const res = await DeviceMotionEvent.requestPermission();
      if (res === 'granted') {
        const wasFirstTime = !airMouseAsked;
        airMousePermitted = true;
        airMouseAsked = true;
        localStorage.setItem(STORAGE_AIRMOUSE_ASKED, '1');
        if (activateIfHolding && airMouseHolding) {
          setAirActive(true);
        } else if (wasFirstTime) {
          showToast('Movimento liberado! Agora segure o ícone para mover.');
        }
        return true;
      } else {
        airMouseHolding = false;
        setAirActive(false);
        showToast('Permissão de movimento negada no iPhone.');
        return false;
      }
    } catch {
      // Alguns navegadores iOS só aceitam requestPermission no evento click
      return false;
    } finally {
      airMouseRequestInFlight = false;
    }
  }

  airBtn.addEventListener('click', () => {
    if (!airMouseVisible) return;
    if (needsMotionPerm() && !airMousePermitted) {
      ensureAirMousePermission(false);
    }
  });

  airBtn.addEventListener('touchstart', (e) => {
    if (!airMouseVisible) return;
    airMouseHolding = true;

    if (!needsMotionPerm() || airMousePermitted) {
      e.preventDefault();
      setAirActive(true);
      return;
    }

    // Já foi autorizado em uso anterior: tenta ativar direto sem bloquear o gatilho
    if (airMouseAsked) {
      ensureAirMousePermission(true);
    }
    // Primeira vez absoluta no iOS: deixa o evento click pedir a permissão nativa uma única vez
  }, { passive: false });

  airBtn.addEventListener('touchend', (e) => {
    airMouseHolding = false;
    if (!airMouseActive) return;
    e.preventDefault();
    setAirActive(false);
  }, { passive: false });

  airBtn.addEventListener('touchcancel', () => {
    airMouseHolding = false;
    setAirActive(false);
  });

  airBtn.addEventListener('mousedown', () => {
    if (!airMouseVisible) return;
    airMouseHolding = true;
    if (!needsMotionPerm() || airMousePermitted) {
      setAirActive(true);
    }
  });
  airBtn.addEventListener('mouseup', () => {
    airMouseHolding = false;
    setAirActive(false);
  });
  airBtn.addEventListener('mouseleave', () => {
    if (airMouseActive) {
      airMouseHolding = false;
      setAirActive(false);
    }
  });
  window.addEventListener('blur', () => {
    airMouseHolding = false;
    setAirActive(false);
  });

  airToggleBtn?.addEventListener('click', () => {
    airMouseVisible = !airMouseVisible;
    localStorage.setItem(STORAGE_AIRMOUSE_VISIBLE, airMouseVisible ? '1' : '0');
    syncAirMouseUi();
    showToast(airMouseVisible ? 'Ícone de movimento ativado no touchpad' : 'Ícone de movimento ocultado do touchpad');
  });

  syncAirMouseUi();

  window.addEventListener('devicemotion', (e) => {
    if (e.rotationRate && (e.rotationRate.alpha !== null || e.rotationRate.beta !== null || e.rotationRate.gamma !== null)) {
      airMousePermitted = true;
    }
    if (!airMouseActive || !e.rotationRate) return;
    const alpha = e.rotationRate.alpha || 0;
    const beta = e.rotationRate.beta || 0;
    const gamma = e.rotationRate.gamma || 0;

    let yaw;
    let pitch;
    if (isIOS) {
      // No iOS Safari: alpha = pitch (cima/baixo); beta (em pé) e gamma (deitado) formam o yaw (esq/dir)
      pitch = alpha;
      const g = e.accelerationIncludingGravity;
      const gy = g ? (g.y || 0) : 0;
      const gz = g ? (g.z || 0) : -9.8;
      const norm = Math.hypot(gy, gz);
      yaw = norm > 1.0 ? (beta * (-gy) + gamma * (-gz)) / norm : gamma;
    } else {
      // Padrão W3C (Android/desktop): alpha = yaw (Z), beta = pitch (X)
      yaw = alpha;
      pitch = beta;
    }

    const deadzone = 3.5;
    const gain = 0.24 * sensitivity;
    const dx = Math.abs(yaw) > deadzone ? -yaw * gain : 0;
    const dy = Math.abs(pitch) > deadzone ? -pitch * gain : 0;
    if (dx !== 0 || dy !== 0) {
      pendingDx += dx;
      pendingDy += dy;
      scheduleFlush();
    }
  });

  // ==================== TECLADO (AO VIVO + RASCUNHO) ====================
  function resetLiveField(shouldFocus = false) {
    const inp = $('liveInput');
    inp.value = SENTINEL;
    lastLiveValue = SENTINEL;
    if (shouldFocus) {
      inp.focus();
    }
    try { inp.setSelectionRange(1, 1); } catch {}
  }

  $('btnModeLive').addEventListener('click', () => {
    keyboardMode = 'live';
    $('btnModeLive').classList.add('btn-primary');
    $('btnModeDraft').classList.remove('btn-primary');
    $('liveKeyArea').classList.remove('hidden');
    $('draftKeyArea').classList.add('hidden');
    resetLiveField(true);
  });

  $('btnModeDraft').addEventListener('click', () => {
    keyboardMode = 'draft';
    $('btnModeDraft').classList.add('btn-primary');
    $('btnModeLive').classList.remove('btn-primary');
    $('draftKeyArea').classList.remove('hidden');
    $('liveKeyArea').classList.add('hidden');
    $('draftInput').focus();
  });

  $('btnSendDraft').addEventListener('click', () => {
    const txt = $('draftInput').value;
    if (!txt) return;
    send({ type: 'text_unicode', text: txt });
    $('draftInput').value = '';
    showToast('Texto enviado');
  });

  function toGraphemes(str) {
    if (typeof Intl !== 'undefined' && Intl.Segmenter) {
      const seg = new Intl.Segmenter('pt-BR', { granularity: 'grapheme' });
      return Array.from(seg.segment(str), (s) => s.segment);
    }
    return Array.from(str);
  }

  const liveInput = $('liveInput');
  let lastLiveEnterAt = 0;

  function triggerLiveEnter(e) {
    const now = Date.now();
    if (now - lastLiveEnterAt < 80) {
      e.preventDefault();
      return;
    }
    lastLiveEnterAt = now;
    e.preventDefault();

    if (isComposing) {
      isComposing = false;
    }
    if (liveInput.value !== lastLiveValue) {
      handleLiveDiff();
    }

    if (activeMods.size > 0) {
      send({ type: 'key_combo', keys: [...activeMods, 'enter'] });
      clearStickyMods();
    } else {
      send({ type: 'key_press', key: 'enter' });
    }
    resetLiveField(true);
  }

  liveInput.addEventListener('compositionstart', () => { isComposing = true; });
  liveInput.addEventListener('compositionend', () => {
    isComposing = false;
    handleLiveDiff();
  });
  liveInput.addEventListener('beforeinput', (e) => {
    if (e.inputType === 'insertLineBreak' || e.inputType === 'insertParagraph') {
      triggerLiveEnter(e);
    }
  });
  liveInput.addEventListener('keydown', (e) => {
    if (e.key === 'Enter' || e.keyCode === 13) {
      triggerLiveEnter(e);
    }
  });
  liveInput.addEventListener('input', () => {
    if (!isComposing) handleLiveDiff();
  });

  function handleLiveDiff() {
    const raw = liveInput.value;
    // Se o usuário apagou até o sentinela, manda Backspace e restaura sentinela!
    if (raw === '' || !raw.startsWith(SENTINEL)) {
      const oldWithoutSentinel = lastLiveValue.startsWith(SENTINEL) ? lastLiveValue.slice(1) : lastLiveValue;
      const oldChars = toGraphemes(oldWithoutSentinel);
      const backCount = Math.max(1, oldChars.length);
      for (let i = 0; i < backCount; i++) send({ type: 'key_press', key: 'backspace' });
      const extra = raw.replaceAll(SENTINEL, '');
      if (extra) send({ type: 'text_unicode', text: extra });
      resetLiveField();
      return;
    }

    const prevClean = lastLiveValue.slice(1);
    const currClean = raw.slice(1);
    const prevG = toGraphemes(prevClean);
    const currG = toGraphemes(currClean);

    let prefix = 0;
    const minLen = Math.min(prevG.length, currG.length);
    while (prefix < minLen && prevG[prefix] === currG[prefix]) prefix++;

    const backspaces = prevG.length - prefix;
    const inserted = currG.slice(prefix).join('');

    for (let i = 0; i < backspaces; i++) send({ type: 'key_press', key: 'backspace' });

    if (inserted) {
      if (activeMods.size > 0 && inserted.length === 1) {
        send({ type: 'key_combo', keys: [...activeMods, inserted.toLowerCase()] });
        clearStickyMods();
        resetLiveField();
        return;
      }
      send({ type: 'text_unicode', text: inserted });
    }

    lastLiveValue = raw;
    if (currG.length > 40) resetLiveField();
  }

  function clearStickyMods() {
    activeMods.clear();
    document.querySelectorAll('.mod-btn').forEach((b) => b.classList.remove('btn-active'));
  }

  document.querySelectorAll('.mod-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      const mod = btn.dataset.mod;
      if (activeMods.has(mod)) activeMods.delete(mod);
      else activeMods.add(mod);
      btn.classList.toggle('btn-active', activeMods.has(mod));
    });
  });

  document.querySelectorAll('[data-key]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.dataset.key;
      if (activeMods.size > 0) {
        send({ type: 'key_combo', keys: [...activeMods, key] });
        clearStickyMods();
      } else {
        send({ type: 'key_press', key });
      }
    });
  });

  document.querySelectorAll('[data-combo]').forEach((btn) => {
    btn.addEventListener('click', () => {
      send({ type: 'key_combo', keys: btn.dataset.combo.split(',') });
      clearStickyMods();
    });
  });

  document.querySelectorAll('[data-combo-confirm]').forEach((btn) => {
    btn.addEventListener('click', () => {
      if (!confirm('Fechar a janela ativa no PC (Alt+F4)?')) return;
      send({ type: 'key_combo', keys: btn.dataset.comboConfirm.split(',') });
    });
  });

  $('btnToggleFKeys').addEventListener('click', () => {
    const grid = $('fKeysGrid');
    const hidden = grid.classList.toggle('hidden');
    $('btnToggleFKeys').textContent = hidden ? 'Mostrar F1–F12' : 'Ocultar F1–F12';
  });

  // ==================== MÍDIA E VOLUME ====================
  document.querySelectorAll('[data-media]').forEach((btn) => {
    btn.addEventListener('click', () => send({ type: 'media_action', action: btn.dataset.media }));
  });

  let volTimer = null;
  $('volumeRange').addEventListener('input', (e) => {
    const val = parseInt(e.target.value, 10);
    $('volumeLabel').textContent = `${val}%`;
    clearTimeout(volTimer);
    volTimer = setTimeout(() => send({ type: 'volume_set', volume: val }), 60);
  });

  $('btnMute').addEventListener('click', () => send({ type: 'volume_mute', toggle: true }));

  // ==================== ABA MAIS ====================
  document.querySelectorAll('[data-browser]').forEach((btn) => {
    btn.addEventListener('click', () => send({ type: 'browser_action', action: btn.dataset.browser }));
  });

  $('btnBrowserGo').addEventListener('click', () => {
    const url = $('browserUrlInput').value.trim();
    if (!url) return;
    send({ type: 'browser_action', action: 'navigate', url });
    $('browserUrlInput').value = '';
  });

  $('btnAltTab').addEventListener('click', () => send({ type: 'key_combo', keys: ['alt', 'tab'] }));
  $('btnRefreshWindows').addEventListener('click', () => send({ type: 'window_list' }));

  document.querySelectorAll('[data-pres]').forEach((btn) => {
    btn.addEventListener('click', () => send({ type: 'presentation_action', action: btn.dataset.pres }));
  });

  $('btnClipSend').addEventListener('click', async () => {
    let txt = '';
    try {
      if (navigator.clipboard && navigator.clipboard.readText) {
        txt = await navigator.clipboard.readText();
      }
    } catch {}
    if (!txt) txt = prompt('Cole ou digite o texto para enviar ao PC:') || '';
    if (!txt) return;
    send({ type: 'clipboard_send', text: txt });
    showToast('Enviado para a área de transferência do PC');
  });

  $('btnClipGet').addEventListener('click', () => send({ type: 'clipboard_get' }));

  document.querySelectorAll('[data-power]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const action = btn.dataset.power;
      const labels = {
        lock: 'Bloquear o PC agora? (Você precisará digitar sua senha no PC para voltar)',
        suspend: 'Colocar o PC em suspensão agora?',
        restart: 'Reiniciar o PC em 30 segundos? (Você poderá cancelar durante a contagem)',
        shutdown: 'Desligar o PC em 30 segundos? (Você poderá cancelar durante a contagem)'
      };
      if (!confirm(labels[action] || 'Confirmar ação de energia?')) return;
      send({ type: 'power_action', action });
    });
  });

  $('btnWakeLockToggle').addEventListener('click', () => {
    wakeLockEnabled = !wakeLockEnabled;
    localStorage.setItem(STORAGE_WAKELOCK, wakeLockEnabled ? '1' : '0');
    syncWakeLock();
  });

  function renderApps(apps) {
    const el = $('appsContainer');
    el.innerHTML = '';
    if (!apps.length) {
      el.innerHTML = '<span class="muted">Cadastre atalhos no painel do PC.</span>';
      return;
    }
    apps.forEach((a) => {
      const b = document.createElement('button');
      b.className = 'btn';
      b.type = 'button';
      b.textContent = `${a.icon || '🚀'} ${a.name}`;
      b.addEventListener('click', () => send({ type: 'app_launch', id: a.id }));
      el.appendChild(b);
    });
  }

  function renderMacros(macros) {
    const el = $('macrosContainer');
    el.innerHTML = '';
    if (!macros.length) {
      el.innerHTML = '<span class="muted">Nenhuma macro cadastrada no painel.</span>';
      return;
    }
    macros.forEach((m) => {
      const b = document.createElement('button');
      b.className = 'btn';
      b.type = 'button';
      b.textContent = `${m.icon || '⚡'} ${m.name}`;
      b.addEventListener('click', () => send({ type: 'macro_run', id: m.id }));
      el.appendChild(b);
    });
  }

  function renderWindowsList(items) {
    const el = $('windowsContainer');
    el.innerHTML = '';
    items.slice(0, 12).forEach((w) => {
      const b = document.createElement('button');
      b.className = 'btn';
      b.type = 'button';
      b.style.justifyContent = 'flex-start';
      b.textContent = `${w.processName}: ${w.title}`.slice(0, 48);
      b.addEventListener('click', () => send({ type: 'window_focus', handle: w.handle }));
      el.appendChild(b);
    });
  }

  // Inicialização
  if (localStorage.getItem(STORAGE_TOKEN)) {
    showMainView();
    connectWs(false);
  } else {
    showPairingView();
  }
})();
