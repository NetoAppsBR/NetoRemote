(() => {
  'use strict';
  const dot = document.getElementById('dot');
  const statusText = document.getElementById('statusText');
  const pairSection = document.getElementById('pairSection');
  const showRepairBtn = document.getElementById('showRepairBtn');
  const pairMsg = document.getElementById('pairMsg');
  const tabsBox = document.getElementById('tabsBox');
  const codeInput = document.getElementById('codeInput');

  const optSkipAd = document.getElementById('optSkipAd');
  const optSkipIntro = document.getElementById('optSkipIntro');
  const optNextEpisode = document.getElementById('optNextEpisode');
  const optStillWatching = document.getElementById('optStillWatching');

  let repairManuallyOpened = false;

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
    });
  }

  [optSkipAd, optSkipIntro, optNextEpisode, optStillWatching].forEach((el) => {
    el.addEventListener('change', saveAutoSkip);
  });

  function refresh() {
    chrome.runtime.sendMessage({ type: 'popup_status' }, (res) => {
      if (!res) return;
      dot.className = 'dot' + (res.connected ? ' ok' : '');
      statusText.textContent = res.connected
        ? 'Conectado ao NetoRemote'
        : (res.paired ? 'Pareado (aguardando servidor)' : 'Não pareado');

      if (res.paired && !repairManuallyOpened) {
        pairSection.classList.add('hidden');
        showRepairBtn.classList.remove('hidden');
      } else {
        pairSection.classList.remove('hidden');
        showRepairBtn.classList.add('hidden');
      }

      applyAutoSkipUi(res.autoSkip);

      if (res.tabs && res.tabs.length > 0) {
        tabsBox.textContent = 'Abas detectadas: ' + res.tabs.map((t) => `${t.site} (${t.playing ? 'tocando' : 'pausado'})`).join(', ');
      } else {
        tabsBox.textContent = 'Nenhuma aba de vídeo detectada.';
      }
    });
  }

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
      if (res && res.ok) {
        pairMsg.textContent = 'Pareado com sucesso!';
        codeInput.value = '';
        repairManuallyOpened = false;
        setTimeout(refresh, 500);
      } else {
        pairMsg.textContent = (res && res.error) || 'Falha ao parear.';
      }
    });
  });

  refresh();
})();
