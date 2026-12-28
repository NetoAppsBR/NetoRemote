(() => {
  'use strict';

  const STORAGE_TOKEN = 'netoremote_token';
  const STORAGE_TAB = 'netoremote_last_tab';
  const STORAGE_SENS = 'netoremote_sens';
  const STORAGE_WAKELOCK = 'netoremote_wakelock';
  const STORAGE_AIRMOUSE_VISIBLE = 'netoremote_airmouse_visible';
  const STORAGE_AIRMOUSE_ASKED = 'netoremote_airmouse_asked';
  const STORAGE_LANG = 'netoremote_lang';
  const SENTINEL = '\u200B'; // Caractere sentinela invisível para Backspace funcionar com campo vazio no iOS

  const I18N = {
    'pt-BR': {
      tapReconnect: 'Toque para reconectar',
      retry: 'Tentar',
      elevatedBanner: 'Janela de administrador ativa no PC. O Windows bloqueia comandos nela.',
      cancel: 'Cancelar',
      pairTitle: 'Parear com o PC',
      pairHelp: 'Abra o painel do NetoRemote no PC (ícone perto do relógio → Parear celular) e digite o código de 6 dígitos aqui.',
      deviceNamePlaceholder: 'Nome deste celular',
      deviceNameDefault: 'Meu Celular',
      pairSubmit: 'Conectar Aparelho',
      airMouseAria: 'Movimento do celular',
      airMouseTitle: 'Segure para mover o mouse com o celular',
      leftClick: 'Clique esquerdo',
      rightClick: 'Clique direito',
      modeLive: 'Ao vivo',
      modeDraft: 'Rascunho',
      liveHint: 'Toque no campo abaixo se as letras não abrirem sozinhas:',
      livePlaceholder: 'Toque aqui para digitar...',
      draftPlaceholder: 'Escreva o texto e toque em Enviar...',
      sendText: 'Enviar Texto',
      keyBackspace: '⌫ Apagar',
      showFKeys: 'Mostrar F1–F12',
      hideFKeys: 'Ocultar F1–F12',
      nowControlling: 'Controlando agora',
      waitingPlayback: 'Aguardando reprodução...',
      nothingPlaying: 'Nada tocando agora',
      windowsGeneralControls: 'Controles gerais do Windows',
      mediaPlay: '▶ Reproduzir',
      mediaPause: '⏸ Pausar',
      mediaPrev: '⏮ Ep. Anterior',
      mediaNext: '⏭ Próximo Ep.',
      mediaSkipIntro: '⏭ Pular Abertura',
      mediaSkipAd: '⏩ Pular Anúncio',
      muteOn: '🔇 Mutado',
      muteOff: '🔊 Mudo',
      mediaFullscreen: '⛶ Tela Cheia',
      secBrowser: 'Navegador (Web)',
      browserBack: '← Voltar',
      browserForward: '→ Avançar',
      browserRefresh: '↻ Atualizar',
      browserNewTab: '+ Aba',
      browserCloseTab: '✕ Fechar',
      browserNextTab: '⇥ Trocar',
      browserUrlPlaceholder: 'Endereço ou busca...',
      browserGo: 'Ir',
      secAppsWindows: 'Apps e Janelas',
      listWindows: 'Listar Janelas',
      secMacros: 'Macros',
      noApps: 'Cadastre atalhos no painel do PC.',
      noMacros: 'Nenhuma macro cadastrada no painel.',
      secPresentation: 'Apresentação',
      presPrev: '◀ Anterior',
      presNext: 'Próximo ▶',
      presStart: 'F5 Iniciar',
      presBlack: 'Tela Preta',
      presExit: 'Esc Sair',
      secClipboard: 'Área de Transferência',
      clipSend: 'Enviar ao PC',
      clipGet: 'Buscar do PC',
      secPower: 'Energia do PC',
      powerLock: '🔒 Bloquear',
      powerSuspend: '🌙 Suspender',
      powerRestart: '↻ Reiniciar',
      powerShutdown: '⏻ Desligar',
      secMouse: 'Mouse',
      sensitivity: 'Sensibilidade',
      secAppOptions: 'Opções do App',
      languageLabel: 'Idioma / Language',
      unpairBtn: 'Desparear este aparelho',
      tabMouse: 'Mouse',
      tabKeyboard: 'Teclado',
      tabMedia: 'Mídia',
      tabMore: 'Mais',
      on: 'LIGADO',
      off: 'DESLIGADO',
      wakeLockLabel: 'Manter tela ligada: ',
      airMouseLabel: 'Movimento do celular no touchpad: ',
      statusUnpaired: 'Sem pareamento',
      statusNoNet: 'Sem rede',
      statusReconnecting: 'Reconectando...',
      statusConnecting: 'Conectando...',
      statusOffline: 'Offline',
      statusConnected: 'Conectado',
      statusDisconnected: 'Desconectado',
      statusFailed: 'Falha',
      offlineNoInternet: 'Sem rede no celular. Conecte no mesmo Wi-Fi do PC.',
      offlineCheckWifi: 'Verifique se o celular e o PC estão no mesmo Wi-Fi e se o NetoRemote está aberto no PC.',
      offlineNoResponse: 'Sem resposta do PC. Verifique se ambos estão no mesmo Wi-Fi e se o PC está ligado.',
      shutdownIn: '{action} o PC em {s}s...',
      shutdownDefaultAction: 'Desligando',
      errCode6Digits: 'Digite os 6 números do código exibido no PC.',
      errInvalidCode: 'Código inválido ou expirado.',
      errCannotReachPc: 'Não consegui falar com o PC. Confira se o celular está no mesmo Wi-Fi e se o PC está ligado.',
      errAccessRevoked: 'Acesso revogado. Pareie novamente.',
      errDeviceDisconnected: 'Este aparelho foi desconectado. Pareie novamente.',
      toastPaired: 'Aparelho pareado com sucesso!',
      toastClipCopied: 'Texto copiado do PC para o celular!',
      promptClipFromPc: 'Texto do PC (copie abaixo):',
      promptClipToPc: 'Cole ou digite o texto para enviar ao PC:',
      toastClipSent: 'Enviado para a área de transferência do PC',
      toastAirGranted: 'Movimento liberado! Agora segure o ícone para mover.',
      toastAirDenied: 'Permissão de movimento negada no celular.',
      toastAirShown: 'Ícone de movimento ativado no touchpad',
      toastAirHidden: 'Ícone de movimento ocultado do touchpad',
      airMouseUnavailable: 'INDISPONÍVEL NO WI-FI HTTP',
      toastAirUnavailable: 'Movimento do celular é bloqueado pelo navegador no Wi-Fi comum. Use o touchpad normalmente.',
      toastTextSent: 'Texto enviado',
      confirmUnpair: 'Remover pareamento deste aparelho? Você precisará digitar um novo código depois.',
      confirmAltF4: 'Fechar a janela ativa no PC (Alt+F4)?',
      confirmLock: 'Bloquear o PC agora? (Você precisará digitar sua senha no PC para voltar)',
      confirmSuspend: 'Colocar o PC em suspensão agora?',
      confirmRestart: 'Reiniciar o PC em 30 segundos? (Você poderá cancelar durante a contagem)',
      confirmShutdown: 'Desligar o PC em 30 segundos? (Você poderá cancelar durante a contagem)',
      confirmPowerFallback: 'Confirmar ação de energia?'
    },
    en: {
      tapReconnect: 'Tap to reconnect',
      retry: 'Retry',
      elevatedBanner: 'Administrator window active on PC. Windows blocks remote input there.',
      cancel: 'Cancel',
      pairTitle: 'Pair with PC',
      pairHelp: 'Open the NetoRemote panel on your PC (tray icon → Pair phone) and enter the 6-digit code here.',
      deviceNamePlaceholder: 'Device name',
      deviceNameDefault: 'My Phone',
      pairSubmit: 'Connect Device',
      airMouseAria: 'Air mouse motion',
      airMouseTitle: 'Hold to move cursor with phone motion',
      leftClick: 'Left click',
      rightClick: 'Right click',
      modeLive: 'Live',
      modeDraft: 'Draft',
      liveHint: 'Tap the field below if the keyboard does not open automatically:',
      livePlaceholder: 'Tap here to type...',
      draftPlaceholder: 'Type text and tap Send...',
      sendText: 'Send Text',
      keyBackspace: '⌫ Backspace',
      showFKeys: 'Show F1–F12',
      hideFKeys: 'Hide F1–F12',
      nowControlling: 'Now controlling',
      waitingPlayback: 'Waiting for playback...',
      nothingPlaying: 'Nothing playing right now',
      windowsGeneralControls: 'General Windows controls',
      mediaPlay: '▶ Play',
      mediaPause: '⏸ Pause',
      mediaPrev: '⏮ Prev. Ep.',
      mediaNext: '⏭ Next Ep.',
      mediaSkipIntro: '⏭ Skip Intro',
      mediaSkipAd: '⏩ Skip Ad',
      muteOn: '🔇 Muted',
      muteOff: '🔊 Mute',
      mediaFullscreen: '⛶ Fullscreen',
      secBrowser: 'Browser (Web)',
      browserBack: '← Back',
      browserForward: '→ Forward',
      browserRefresh: '↻ Refresh',
      browserNewTab: '+ Tab',
      browserCloseTab: '✕ Close',
      browserNextTab: '⇥ Switch',
      browserUrlPlaceholder: 'URL or search...',
      browserGo: 'Go',
      secAppsWindows: 'Apps & Windows',
      listWindows: 'List Windows',
      secMacros: 'Macros',
      noApps: 'Add shortcuts in the PC panel.',
      noMacros: 'No macros configured in the panel.',
      secPresentation: 'Presentation',
      presPrev: '◀ Previous',
      presNext: 'Next ▶',
      presStart: 'F5 Start',
      presBlack: 'Black Screen',
      presExit: 'Esc Exit',
      secClipboard: 'Clipboard',
      clipSend: 'Send to PC',
      clipGet: 'Get from PC',
      secPower: 'PC Power',
      powerLock: '🔒 Lock',
      powerSuspend: '🌙 Sleep',
      powerRestart: '↻ Restart',
      powerShutdown: '⏻ Shut Down',
      secMouse: 'Mouse',
      sensitivity: 'Sensitivity',
      secAppOptions: 'App Options',
      languageLabel: 'Language / Idioma',
      unpairBtn: 'Unpair this device',
      tabMouse: 'Mouse',
      tabKeyboard: 'Keyboard',
      tabMedia: 'Media',
      tabMore: 'More',
      on: 'ON',
      off: 'OFF',
      wakeLockLabel: 'Keep screen awake: ',
      airMouseLabel: 'Air mouse button on touchpad: ',
      statusUnpaired: 'Not paired',
      statusNoNet: 'No network',
      statusReconnecting: 'Reconnecting...',
      statusConnecting: 'Connecting...',
      statusOffline: 'Offline',
      statusConnected: 'Connected',
      statusDisconnected: 'Disconnected',
      statusFailed: 'Error',
      offlineNoInternet: 'No network on phone. Connect to the same Wi-Fi as your PC.',
      offlineCheckWifi: 'Make sure your phone and PC are on the same Wi-Fi and NetoRemote is running on the PC.',
      offlineNoResponse: 'No response from PC. Make sure both devices are on the same Wi-Fi and the PC is awake.',
      shutdownIn: '{action} PC in {s}s...',
      shutdownDefaultAction: 'Shutting down',
      errCode6Digits: 'Enter the 6-digit code shown on your PC.',
      errInvalidCode: 'Invalid or expired code.',
      errCannotReachPc: 'Could not reach PC. Make sure your phone is on the same Wi-Fi and the PC is awake.',
      errAccessRevoked: 'Access revoked. Please pair again.',
      errDeviceDisconnected: 'This device was disconnected. Please pair again.',
      toastPaired: 'Device paired successfully!',
      toastClipCopied: 'Text copied from PC to phone!',
      promptClipFromPc: 'Text from PC (copy below):',
      promptClipToPc: 'Paste or type text to send to PC:',
      toastClipSent: 'Sent to PC clipboard',
      toastAirGranted: 'Motion enabled! Hold the icon to move the cursor.',
      toastAirDenied: 'Motion permission denied on phone.',
      toastAirShown: 'Air mouse icon enabled on touchpad',
      toastAirHidden: 'Air mouse icon hidden from touchpad',
      airMouseUnavailable: 'UNAVAILABLE ON HTTP WI-FI',
      toastAirUnavailable: 'Phone motion sensors are blocked by mobile browsers over plain HTTP Wi-Fi. Use the touchpad normally.',
      toastTextSent: 'Text sent',
      confirmUnpair: 'Unpair this device? You will need a new code to reconnect.',
      confirmAltF4: 'Close the active window on your PC (Alt+F4)?',
      confirmLock: 'Lock the PC now? (You will need to enter your password on the PC to unlock)',
      confirmSuspend: 'Put the PC to sleep now?',
      confirmRestart: 'Restart the PC in 30 seconds? (You can cancel during the countdown)',
      confirmShutdown: 'Shut down the PC in 30 seconds? (You can cancel during the countdown)',
      confirmPowerFallback: 'Confirm power action?'
    }
  };

  let currentLang = localStorage.getItem(STORAGE_LANG) === 'en' ? 'en' : 'pt-BR';
  let lastStatusState = { state: 'warn', key: 'statusConnecting', rawText: null };
  let lastMutedState = false;
  let lastAppsList = [];
  let lastMacrosList = [];
  let lastNowPlaying = null;

  function t(key, vars) {
    const dict = I18N[currentLang] || I18N['pt-BR'];
    let text = Object.prototype.hasOwnProperty.call(dict, key) ? dict[key] : (I18N['pt-BR'][key] || key);
    if (vars) {
      for (const k of Object.keys(vars)) {
        text = text.replace(new RegExp(`\\{${k}\\}`, 'g'), String(vars[k]));
      }
    }
    return text;
  }

  function applyLanguage(lang, persist = true) {
    currentLang = lang === 'en' ? 'en' : 'pt-BR';
    if (persist) localStorage.setItem(STORAGE_LANG, currentLang);
    document.documentElement.lang = currentLang === 'en' ? 'en' : 'pt-BR';

    document.querySelectorAll('[data-i18n]').forEach((el) => {
      el.textContent = t(el.dataset.i18n);
    });
    document.querySelectorAll('[data-i18n-placeholder]').forEach((el) => {
      el.placeholder = t(el.dataset.i18nPlaceholder);
    });
    document.querySelectorAll('[data-i18n-title]').forEach((el) => {
      el.title = t(el.dataset.i18nTitle);
    });
    document.querySelectorAll('[data-i18n-aria]').forEach((el) => {
      el.setAttribute('aria-label', t(el.dataset.i18nAria));
    });
    document.querySelectorAll('.lang-choice-btn').forEach((btn) => {
      btn.classList.toggle('btn-primary', btn.dataset.langSet === currentLang);
    });

    const devInput = $('deviceNameInput');
    if (devInput && (devInput.value === 'Meu Celular' || devInput.value === 'Meu iPhone' || devInput.value === 'My Phone')) {
      devInput.value = t('deviceNameDefault');
    }

    const fGrid = $('fKeysGrid');
    const fBtn = $('btnToggleFKeys');
    if (fBtn && fGrid) {
      fBtn.textContent = fGrid.classList.contains('hidden') ? t('showFKeys') : t('hideFKeys');
    }

    const muteBtn = $('btnMute');
    if (muteBtn) muteBtn.textContent = lastMutedState ? t('muteOn') : t('muteOff');

    if ($('btnWakeLockToggle')) {
      $('btnWakeLockToggle').textContent = t('wakeLockLabel') + (wakeLockEnabled ? t('on') : t('off'));
    }
    if ($('btnAirMouseToggle')) {
      $('btnAirMouseToggle').textContent = t('airMouseLabel') + (airMouseVisible ? t('on') : t('off'));
    }

    if (lastStatusState.rawText) {
      setStatus(lastStatusState.state, lastStatusState.rawText);
    } else if (lastStatusState.key) {
      setStatusKey(lastStatusState.state, lastStatusState.key);
    }

    if (lastNowPlaying) {
      $('nowPlayingTitle').textContent = lastNowPlaying.title;
      $('nowPlayingSub').textContent = lastNowPlaying.sub;
    } else if ($('nowPlayingTitle') && $('nowPlayingSub')) {
      $('nowPlayingTitle').textContent = t('nothingPlaying');
      $('nowPlayingSub').textContent = t('windowsGeneralControls');
    }

    if ($('appsContainer')) renderApps(lastAppsList);
    if ($('macrosContainer')) renderMacros(lastMacrosList);
  }

  function setStatusKey(state, key) {
    lastStatusState = { state, key, rawText: null };
    setStatus(state, t(key));
  }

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
    $('btnWakeLockToggle').textContent = t('wakeLockLabel') + (wakeLockEnabled ? t('on') : t('off'));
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
    setStatusKey('warn', 'statusUnpaired');
  }

  function showMainView() {
    $('pairingView').classList.add('hidden');
    $('mainView').classList.remove('hidden');
    $('tabbar').classList.remove('hidden');
    selectTab(localStorage.getItem(STORAGE_TAB) || 'mouse');
  }

  $('pairSubmitBtn').addEventListener('click', async () => {
    const code = $('pairCodeInput').value.replace(/\D/g, '');
    const deviceName = $('deviceNameInput').value.trim() || t('deviceNameDefault');
    $('pairError').textContent = '';

    if (code.length !== 6) {
      $('pairError').textContent = t('errCode6Digits');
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
        $('pairError').textContent = (currentLang === 'en' ? t('errInvalidCode') : (data.error || t('errInvalidCode')));
        return;
      }
      localStorage.setItem(STORAGE_TOKEN, data.token);
      $('pairCodeInput').value = '';
      showMainView();
      connectWs(true);
      showToast(t('toastPaired'));
    } catch {
      $('pairError').textContent = t('errCannotReachPc');
    }
  });

  $('btnUnpair').addEventListener('click', () => {
    if (!confirm(t('confirmUnpair'))) return;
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
      setStatusKey('err', 'statusNoNet');
      showOfflineBanner(t('offlineNoInternet'));
      scheduleReconnect(3000);
      return;
    }

    closeWs();
    setStatusKey('warn', immediate ? 'statusReconnecting' : 'statusConnecting');

    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
    const url = `${proto}//${location.host}/ws/phone`;

    try {
      ws = new WebSocket(url);
    } catch {
      setStatusKey('err', 'statusOffline');
      showOfflineBanner(t('offlineCheckWifi'));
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
        setStatusKey('ok', 'statusConnected');
        send({ type: 'status_request' });
        syncWakeLock();
        return;
      }

      if (msg.type === 'auth_fail') {
        localStorage.removeItem(STORAGE_TOKEN);
        closeWs();
        showPairingView(currentLang === 'en' ? t('errAccessRevoked') : (msg.error || t('errAccessRevoked')));
        return;
      }

      if (msg.type === 'pong') {
        lastPongAt = Date.now();
        if (lastPingSentAt > 0) {
          const rtt = Math.round(performance.now() - lastPingSentAt);
          lastStatusState = { state: 'ok', key: null, rawText: `Online ${rtt}ms` };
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
            .then(() => showToast(t('toastClipCopied')))
            .catch(() => prompt(t('promptClipFromPc'), msg.text || ''));
        } else {
          prompt(t('promptClipFromPc'), msg.text || '');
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
      setStatusKey('err', 'statusDisconnected');
      if (ev.code === 4001) {
        localStorage.removeItem(STORAGE_TOKEN);
        showPairingView(t('errDeviceDisconnected'));
        return;
      }
      showOfflineBanner(t('offlineNoResponse'));
      scheduleReconnect(2000);
    };

    socket.onerror = () => {
      if (socket !== ws) return;
      setStatusKey('err', 'statusFailed');
    };
  }

  function applyServerState(s) {
    $('elevatedBanner').classList.toggle('hidden', !s.elevatedWindow);

    if (s.shutdownPending && s.shutdownSecondsRemaining > 0) {
      let actionLabel = s.shutdownAction || t('shutdownDefaultAction');
      if (currentLang === 'en') {
        if (/reinici/i.test(actionLabel)) actionLabel = 'Restarting';
        else actionLabel = 'Shutting down';
      }
      $('shutdownText').textContent = t('shutdownIn', { action: actionLabel, s: s.shutdownSecondsRemaining });
      $('shutdownBanner').classList.remove('hidden');
    } else {
      $('shutdownBanner').classList.add('hidden');
    }

    if (typeof s.volume === 'number') {
      $('volumeRange').value = s.volume;
      $('volumeLabel').textContent = `${s.volume}%`;
    }
    if (typeof s.muted === 'boolean') {
      lastMutedState = s.muted;
      $('btnMute').textContent = s.muted ? t('muteOn') : t('muteOff');
      $('btnMute').classList.toggle('btn-active', s.muted);
    }

    if (s.nowPlayingTitle) {
      lastNowPlaying = { title: s.nowPlayingTitle, sub: s.nowPlayingSource || '' };
      $('nowPlayingTitle').textContent = s.nowPlayingTitle;
      $('nowPlayingSub').textContent = s.nowPlayingSource || '';
    } else {
      lastNowPlaying = null;
      $('nowPlayingTitle').textContent = t('nothingPlaying');
      $('nowPlayingSub').textContent = t('windowsGeneralControls');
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
  const airMouseSupported = Boolean(window.isSecureContext && typeof DeviceMotionEvent !== 'undefined');
  const needsMotionPerm = () =>
    typeof DeviceMotionEvent !== 'undefined' && typeof DeviceMotionEvent.requestPermission === 'function';

  function setAirActive(active) {
    const next = Boolean(active && airMouseVisible && airMouseSupported);
    airMouseActive = next;
    airBtn.classList.toggle('active', next);
    touchpadShell?.classList.toggle('air-active', next);
  }

  function syncAirMouseUi() {
    if (!airMouseSupported) {
      if (airToggleBtn) {
        airToggleBtn.textContent = t('airMouseLabel') + t('airMouseUnavailable');
      }
      airBtn.classList.add('hidden');
      airMouseHolding = false;
      setAirActive(false);
      return;
    }
    if (airToggleBtn) {
      airToggleBtn.textContent = t('airMouseLabel') + (airMouseVisible ? t('on') : t('off'));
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
          showToast(t('toastAirGranted'));
        }
        return true;
      } else {
        airMouseHolding = false;
        setAirActive(false);
        showToast(t('toastAirDenied'));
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
    if (!airMouseSupported) {
      showToast(t('toastAirUnavailable'));
      return;
    }
    airMouseVisible = !airMouseVisible;
    localStorage.setItem(STORAGE_AIRMOUSE_VISIBLE, airMouseVisible ? '1' : '0');
    syncAirMouseUi();
    showToast(airMouseVisible ? t('toastAirShown') : t('toastAirHidden'));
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
    showToast(t('toastTextSent'));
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
    const mod = btn.dataset.mod;
    if (mod === 'win') {
      // Toque rápido abre/fecha o Menu Iniciar; segurar (~450ms) trava como modificador (ex.: Win + E/R/D).
      let holdTimer = null;
      let longPressed = false;
      const clearHoldTimer = () => {
        if (holdTimer !== null) {
          clearTimeout(holdTimer);
          holdTimer = null;
        }
      };

      btn.addEventListener('pointerdown', () => {
        longPressed = false;
        clearHoldTimer();
        if (activeMods.has('win')) return;
        holdTimer = setTimeout(() => {
          holdTimer = null;
          longPressed = true;
          activeMods.add('win');
          btn.classList.add('btn-active');
          if (navigator.vibrate) navigator.vibrate(15);
        }, 450);
      });
      btn.addEventListener('pointerup', clearHoldTimer);
      btn.addEventListener('pointercancel', clearHoldTimer);
      btn.addEventListener('pointerleave', clearHoldTimer);
      btn.addEventListener('contextmenu', (e) => e.preventDefault());

      btn.addEventListener('click', () => {
        clearHoldTimer();
        if (longPressed) {
          longPressed = false;
          return;
        }
        if (activeMods.has('win')) {
          activeMods.delete('win');
          btn.classList.remove('btn-active');
          return;
        }
        if (activeMods.size > 0) {
          send({ type: 'key_combo', keys: [...activeMods, 'win'] });
          clearStickyMods();
        } else {
          send({ type: 'key_press', key: 'win' });
        }
      });
      return;
    }

    btn.addEventListener('click', () => {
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
      if (!confirm(t('confirmAltF4'))) return;
      send({ type: 'key_combo', keys: btn.dataset.comboConfirm.split(',') });
    });
  });

  $('btnToggleFKeys').addEventListener('click', () => {
    const grid = $('fKeysGrid');
    const hidden = grid.classList.toggle('hidden');
    $('btnToggleFKeys').textContent = hidden ? t('showFKeys') : t('hideFKeys');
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
    if (!txt) txt = prompt(t('promptClipToPc')) || '';
    if (!txt) return;
    send({ type: 'clipboard_send', text: txt });
    showToast(t('toastClipSent'));
  });

  $('btnClipGet').addEventListener('click', () => send({ type: 'clipboard_get' }));

  document.querySelectorAll('[data-power]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const action = btn.dataset.power;
      const labels = {
        lock: t('confirmLock'),
        suspend: t('confirmSuspend'),
        restart: t('confirmRestart'),
        shutdown: t('confirmShutdown')
      };
      if (!confirm(labels[action] || t('confirmPowerFallback'))) return;
      send({ type: 'power_action', action });
    });
  });

  $('btnWakeLockToggle').addEventListener('click', () => {
    wakeLockEnabled = !wakeLockEnabled;
    localStorage.setItem(STORAGE_WAKELOCK, wakeLockEnabled ? '1' : '0');
    syncWakeLock();
  });

  document.querySelectorAll('.lang-choice-btn').forEach((btn) => {
    btn.addEventListener('click', () => applyLanguage(btn.dataset.langSet, true));
  });

  function renderApps(apps) {
    lastAppsList = Array.isArray(apps) ? apps : [];
    const el = $('appsContainer');
    el.innerHTML = '';
    if (!lastAppsList.length) {
      el.innerHTML = `<span class="muted">${t('noApps')}</span>`;
      return;
    }
    lastAppsList.forEach((a) => {
      const b = document.createElement('button');
      b.className = 'btn';
      b.type = 'button';
      b.textContent = `${a.icon || '🚀'} ${a.name}`;
      b.addEventListener('click', () => send({ type: 'app_launch', id: a.id }));
      el.appendChild(b);
    });
  }

  function renderMacros(macros) {
    lastMacrosList = Array.isArray(macros) ? macros : [];
    const el = $('macrosContainer');
    el.innerHTML = '';
    if (!lastMacrosList.length) {
      el.innerHTML = `<span class="muted">${t('noMacros')}</span>`;
      return;
    }
    lastMacrosList.forEach((m) => {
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
  applyLanguage(currentLang, false);
  if (localStorage.getItem(STORAGE_TOKEN)) {
    showMainView();
    connectWs(false);
  } else {
    showPairingView();
  }
})();
