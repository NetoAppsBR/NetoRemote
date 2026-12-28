(() => {
  'use strict';
  const DEFAULT_PAIR_MSG = 'Gere o código no painel local do NetoRemote.';

  const dot = document.getElementById('dot');
  const statusText = document.getElementById('statusText');
  const remoteDetails = document.getElementById('remoteDetails');
  const pairSection = document.getElementById('pairSection');
  const showRepairBtn = document.getElementById('showRepairBtn');
  const pairMsg = document.getElementById('pairMsg');
  const tabsBox = document.getElementById('tabsBox');
  const codeInput = document.getElementById('codeInput');

  const optSkipAd = document.getElementById('optSkipAd');
  const optSkipIntro = document.getElementById('optSkipIntro');
  const optNextEpisode = document.getElementById('optNextEpisode');
  const optStillWatching = document.getElementById('optStillWatching');
  const optRemoteControl = document.getElementById('optRemoteControl');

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
    const remoteOn = !!res.remoteControlEnabled;
    optRemoteControl.checked = remoteOn;

    if (!remoteOn) {
      clearReconnectTimers();
      repairManuallyOpened = false;
      pairMsg.textContent = DEFAULT_PAIR_MSG;
      dot.className = 'dot ok';
      statusText.textContent = 'Pulo automático ativo';
      remoteDetails.classList.add('hidden');
    } else {
      remoteDetails.classList.remove('hidden');
      dot.className = 'dot ' + (res.connected ? 'ok' : 'warn');
      statusText.textContent = res.connected
        ? 'Conectado ao NetoRemote'
        : (res.paired ? 'Pareado (aguardando aplicativo no PC)' : 'Controle remoto: falta parear');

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
      tabsBox.textContent = 'Abas detectadas: ' + res.tabs.map((t) => `${t.site} (${t.playing ? 'tocando' : 'pausado'})`).join(', ');
    } else {
      tabsBox.textContent = 'Nenhuma aba de vídeo detectada.';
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

  document.getElementById('pairBtn').addEventListener('click', () => {
    const code = codeInput.value.replace(/\D/g, '');
    if (code.length !== 6) {
      pairMsg.textContent = 'Digite o código de 6 dígitos.';
      return;
    }
    chrome.runtime.sendMessage({ type: 'popup_pair', code, browserName: detectBrowserName() }, (res) => {
      if (chrome.runtime.lastError) {
        pairMsg.textContent = 'Falha ao falar com a extensão. Tente novamente.';
        return;
      }
      if (res && res.ok) {
        pairMsg.textContent = 'Pareado com sucesso!';
        codeInput.value = '';
        repairManuallyOpened = false;
        if (optRemoteControl.checked) scheduleReconnectRefresh();
      } else {
        pairMsg.textContent = (res && res.error) || 'Falha ao parear.';
      }
    });
  });

  refresh();
})();
