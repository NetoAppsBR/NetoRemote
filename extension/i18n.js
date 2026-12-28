// Dicionário bilíngue da extensão NetoRemote (padrão: pt-BR, opcional: en)
(function (root) {
  'use strict';

  const STORAGE_LANG = 'ui_language';
  const DEFAULT_LANG = 'pt-BR';

  const STRINGS = {
    'pt-BR': {
      statusAutoSkipActive: 'Pulo automático ativo',
      statusConnected: 'Conectado ao NetoRemote',
      statusPairedWaiting: 'Pareado (aguardando aplicativo no PC)',
      statusNeedsPairing: 'Controle remoto: falta parear',
      secAutoSkip: 'Pulo Automático',
      optSkipAdTitle: 'Pular anúncios',
      optSkipAdSub: 'YouTube/streaming — clica assim que liberar',
      optSkipIntroTitle: 'Pular abertura e resumo',
      optSkipIntroSub: 'Espera 5s com botão Cancelar (Esc)',
      optNextEpTitle: 'Próximo episódio',
      optNextEpSub: 'Nos créditos — espera 5s com Cancelar',
      optStillWatchingTitle: '"Ainda está assistindo?"',
      optStillWatchingSub: 'Confirma sozinho para não pausar',
      secRemote: 'Controle Remoto (Opcional)',
      optRemoteTitle: 'Ativar mouse e controle remoto',
      optRemoteSub: 'Conecta com o app NetoRemote no Windows',
      remoteNoteHtml: 'Requer o aplicativo <strong>NetoRemote no Windows</strong> (Parte 2) instalado e aberto perto do relógio.',
      codePlaceholder: 'Código 6 dígitos',
      pairBtn: 'Parear Extensão',
      pairDefaultMsg: 'Gere o código no painel local do NetoRemote.',
      repairBtn: 'Reparear extensão com novo código',
      tabsNone: 'Nenhuma aba de vídeo detectada.',
      tabsDetectedPrefix: 'Abas detectadas: ',
      tabPlaying: 'tocando',
      tabPaused: 'pausado',
      errCodeLength: 'Digite o código de 6 dígitos.',
      errExtComm: 'Falha ao falar com a extensão. Tente novamente.',
      errPairFailed: 'Falha ao parear.',
      errPairCancelled: 'Controle remoto foi desligado durante o pareamento.',
      errInvalidCode: 'Código inválido.',
      errServerNotFound: 'Servidor NetoRemote não encontrado em 127.0.0.1:{port}',
      pairSuccess: 'Pareado com sucesso!',
      bannerIntro: 'Pulando abertura',
      bannerNext: 'Próximo episódio',
      bannerIn: '{label} em {seconds}s',
      bannerCancel: 'Cancelar (Esc)',
      toastAdSkipped: 'Anúncio pulado automaticamente',
      toastStillWatching: 'Confirmado: continuando reprodução'
    },
    en: {
      statusAutoSkipActive: 'Auto-skip active',
      statusConnected: 'Connected to NetoRemote',
      statusPairedWaiting: 'Paired (waiting for Windows app)',
      statusNeedsPairing: 'Remote control: pairing required',
      secAutoSkip: 'Auto-Skip',
      optSkipAdTitle: 'Skip ads',
      optSkipAdSub: 'YouTube/streaming — clicks as soon as available',
      optSkipIntroTitle: 'Skip intro & recap',
      optSkipIntroSub: 'Waits 5s with a Cancel button (Esc)',
      optNextEpTitle: 'Next episode',
      optNextEpSub: 'During credits — waits 5s with Cancel',
      optStillWatchingTitle: '"Are you still watching?"',
      optStillWatchingSub: 'Confirms automatically so playback never pauses',
      secRemote: 'Remote Control (Optional)',
      optRemoteTitle: 'Enable remote mouse & control',
      optRemoteSub: 'Connects to the NetoRemote Windows app',
      remoteNoteHtml: 'Requires the <strong>NetoRemote Windows app</strong> (Part 2) installed and running in the system tray.',
      codePlaceholder: '6-digit code',
      pairBtn: 'Pair Extension',
      pairDefaultMsg: 'Generate a code in the NetoRemote local panel.',
      repairBtn: 'Re-pair extension with a new code',
      tabsNone: 'No video tabs detected.',
      tabsDetectedPrefix: 'Detected tabs: ',
      tabPlaying: 'playing',
      tabPaused: 'paused',
      errCodeLength: 'Enter the 6-digit code.',
      errExtComm: 'Could not reach the extension. Please try again.',
      errPairFailed: 'Pairing failed.',
      errPairCancelled: 'Remote control was turned off during pairing.',
      errInvalidCode: 'Invalid code.',
      errServerNotFound: 'NetoRemote server not found at 127.0.0.1:{port}',
      pairSuccess: 'Paired successfully!',
      bannerIntro: 'Skipping intro',
      bannerNext: 'Next episode',
      bannerIn: '{label} in {seconds}s',
      bannerCancel: 'Cancel (Esc)',
      toastAdSkipped: 'Ad skipped automatically',
      toastStillWatching: 'Confirmed: continuing playback'
    }
  };

  function normalizeLang(lang) {
    return lang === 'en' ? 'en' : DEFAULT_LANG;
  }

  function t(lang, key, vars) {
    const code = normalizeLang(lang);
    const dict = STRINGS[code] || STRINGS[DEFAULT_LANG];
    let text = Object.prototype.hasOwnProperty.call(dict, key)
      ? dict[key]
      : (STRINGS[DEFAULT_LANG][key] || key);
    if (vars) {
      for (const k of Object.keys(vars)) {
        text = text.replace(new RegExp(`\\{${k}\\}`, 'g'), String(vars[k]));
      }
    }
    return text;
  }

  const api = { STORAGE_LANG, DEFAULT_LANG, STRINGS, normalizeLang, t };
  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  } else {
    root.NetoI18n = api;
  }
})(typeof globalThis !== 'undefined' ? globalThis : window);
