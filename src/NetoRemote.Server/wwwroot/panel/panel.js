(() => {
  'use strict';

  const STORAGE_LANG = 'netoremote_lang';
  const I18N = {
    'pt-BR': {
      docTitle: 'NetoRemote — Painel de Configuração',
      panelTitle: 'NetoRemote — Painel Local',
      loadingStatus: 'Carregando status...',
      statusSummary: 'Porta celular: {phonePort} • Porta local: {localPort} • {state}',
      statePaused: 'PAUSADO',
      stateActive: 'ATIVO',
      lanNotConnected: 'Wi-Fi: sem rede local',
      extConnected: 'Extensão: conectada',
      extOffline: 'Extensão: offline',
      sec1Title: '1. Parear Celular',
      sec1Help: '1) Conecte o celular no <strong>mesmo Wi-Fi</strong> do PC, aponte a câmera para o QR Code e abra no navegador.<br>2) Toque em <strong>Compartilhar → Adicionar à Tela de Início</strong>.<br>3) Abra o ícone <strong>NetoRemote</strong> na Tela de Início e digite o código abaixo.',
      lblLanIpSelect: 'Trocar endereço de rede do QR Code',
      btnGenPhoneCode: 'Gerar Código de 6 Dígitos',
      phoneCodeInfo: 'Uso único, válido por 5 minutos.',
      pairedDevicesTitle: 'Aparelhos Pareados',
      thName: 'Nome',
      thPairedAt: 'Pareado em',
      thAction: 'Ação',
      sec2Title: '2. Extensão do Navegador (Brave / Chrome / Edge)',
      sec2Help: 'A extensão permite controlar YouTube, Netflix, Prime Video, Disney+, Max e Crunchyroll direto nas abas, sem perder o foco.',
      btnGenExtCode: 'Gerar Código para Extensão',
      sec2Info: 'Carregue a pasta instalada em <code>%LOCALAPPDATA%\\Programs\\NetoRemote\\extension</code> no modo desenvolvedor e cole o código acima no ícone da extensão.',
      thBrowser: 'Navegador',
      sec3Title: '3. Alexa+ via Sinric Pro',
      sec3Notice: 'Crie apenas 1 dispositivo tipo <strong>TV</strong> chamado <strong>Computador</strong> no Sinric Pro. O NetoRemote usa somente o Device ID dele e não interfere em outros projetos da sua conta.',
      lblSinricKey: 'App Key (salva cifrada com DPAPI)',
      lblSinricSecret: 'App Secret (salva cifrada com DPAPI)',
      lblSinricDevice: 'Device ID do dispositivo "Computador"',
      keepCurrentPlaceholder: 'Deixe vazio para manter a atual',
      btnSaveSinric: 'Salvar e Conectar Sinric Pro',
      sinricLogsTitle: 'Últimos Comandos Recebidos da Alexa+',
      sec4Title: '4. Player Local (VLC)',
      lblVlcPort: 'Porta HTTP local do VLC (somente 127.0.0.1)',
      lblVlcPass: 'Senha HTTP do VLC (salva cifrada com DPAPI)',
      lblSkipIntroSec: 'Segundos para "Pular abertura" em arquivo local',
      btnSaveVlc: 'Salvar Configuração do VLC',
      btnTestVlc: 'Testar Conexão VLC',
      sec5Title: '5. Atalhos de Programas e Sites',
      sec5Help: 'O celular só pode abrir itens cadastrados aqui (nunca comandos arbitrários).',
      lblAppName: 'Nome no botão',
      lblAppKind: 'Tipo',
      optKindUrl: 'Site (abrir no navegador)',
      optKindApp: 'Programa instalado (.exe)',
      lblAppTarget: 'Endereço HTTPS ou caminho do programa',
      lblAppIcon: 'Ícone (emoji)',
      btnAddApp: 'Adicionar Atalho',
      thShortcut: 'Atalho',
      thType: 'Tipo',
      thTarget: 'Destino',
      sec6Title: '6. Macros Personalizadas',
      sec6Help: 'Combine atalhos de teclado, esperas e abertura de atalhos cadastrados em um só botão no celular.',
      lblMacroName: 'Nome da Macro',
      macroNamePlaceholder: 'Ex.: Modo Cinema',
      lblMacroIcon: 'Ícone',
      lblMacroSteps: 'Passos (separados por <code>;</code>: <code>combo:win,d</code>, <code>key:f11</code>, <code>delay:500</code>, <code>app:ID</code>)',
      btnAddMacro: 'Salvar Macro',
      thMacro: 'Macro',
      thSteps: 'Passos',
      sec7Title: '7. Segurança, Rede Wi-Fi e Modo Administrador',
      lblLocalHostOverride: 'IP local manual (opcional — deixe vazio para detectar automaticamente)',
      localHostOverridePlaceholder: 'Ex.: 192.168.1.50',
      lanSecurityNote: 'O NetoRemote aceita conexões apenas de aparelhos na mesma rede Wi-Fi/local. Se o celular não abrir o endereço, verifique se a rede do Windows está marcada como Rede Privada.',
      btnSaveSecurity: 'Salvar Rede e Segurança',
      adminTitle: 'Controlar janelas de administrador (Desligado por padrão)',
      adminHelp: 'Por padrão o NetoRemote roda sem privilégios de administrador. Ative esta opção apenas se precisar controlar janelas elevadas (cria tarefa agendada com privilégios máximos; apps abertos pelos atalhos continuam sem elevação; tela de bloqueio e UAC continuam fora do escopo).',
      adminEnable: 'Ativar modo administrador',
      adminDisable: 'Desativar modo administrador',
      emptyDevices: 'Nenhum aparelho pareado ainda.',
      emptyExtensions: 'Nenhuma extensão pareada ainda.',
      emptyApps: 'Nenhum atalho cadastrado.',
      emptyMacros: 'Nenhuma macro cadastrada.',
      emptySinricLogs: 'Nenhum comando recebido ainda.',
      btnRevoke: 'Revogar',
      btnRemove: 'Remover',
      logRejected: 'Rejeitado',
      toastSessionExpired: 'Sessão expirada. Abra o painel novamente pelo ícone perto do relógio.',
      toastDeviceRevoked: 'Aparelho revogado.',
      toastExtRevoked: 'Extensão revogada.',
      toastAppRemoved: 'Atalho removido.',
      toastMacroRemoved: 'Macro removida.',
      toastPhoneCodeGen: 'Novo código gerado (válido por 5 minutos).',
      toastExtCodeGen: 'Código para extensão gerado!',
      toastSinricSaved: 'Configuração do Sinric Pro salva com segurança (DPAPI).',
      toastVlcSaved: 'Configuração do VLC salva!',
      toastVlcOk: 'VLC respondeu!',
      toastVlcFail: 'VLC não respondeu.',
      toastAppAdded: 'Atalho adicionado!',
      toastMacroSaved: 'Macro salva!',
      toastSecuritySaved: 'Configurações de rede e segurança salvas!',
      toastUpdated: 'Atualizado.'
    },
    en: {
      docTitle: 'NetoRemote — Settings Panel',
      panelTitle: 'NetoRemote — Local Panel',
      loadingStatus: 'Loading status...',
      statusSummary: 'Phone port: {phonePort} • Local port: {localPort} • {state}',
      statePaused: 'PAUSED',
      stateActive: 'ACTIVE',
      lanNotConnected: 'Wi-Fi: no local network',
      extConnected: 'Extension: connected',
      extOffline: 'Extension: offline',
      sec1Title: '1. Pair Phone',
      sec1Help: '1) Connect your phone to the <strong>same Wi-Fi</strong> as your PC, scan the QR Code and open it in the browser.<br>2) Tap <strong>Share → Add to Home Screen</strong>.<br>3) Open the <strong>NetoRemote</strong> icon on your Home Screen and enter the code below.',
      lblLanIpSelect: 'Switch QR Code network address',
      btnGenPhoneCode: 'Generate 6-Digit Code',
      phoneCodeInfo: 'One-time use, valid for 5 minutes.',
      pairedDevicesTitle: 'Paired Devices',
      thName: 'Name',
      thPairedAt: 'Paired at',
      thAction: 'Action',
      sec2Title: '2. Browser Extension (Brave / Chrome / Edge)',
      sec2Help: 'The extension controls YouTube, Netflix, Prime Video, Disney+, Max, and Crunchyroll directly inside tabs without losing focus.',
      btnGenExtCode: 'Generate Extension Code',
      sec2Info: 'Load the installed folder at <code>%LOCALAPPDATA%\\Programs\\NetoRemote\\extension</code> in developer mode and enter the code above in the extension icon.',
      thBrowser: 'Browser',
      sec3Title: '3. Alexa+ via Sinric Pro',
      sec3Notice: 'Create just 1 <strong>TV</strong> device in Sinric Pro. NetoRemote uses only its Device ID and does not interfere with other projects on your account.',
      lblSinricKey: 'App Key (stored encrypted with DPAPI)',
      lblSinricSecret: 'App Secret (stored encrypted with DPAPI)',
      lblSinricDevice: 'Device ID of your TV device',
      keepCurrentPlaceholder: 'Leave empty to keep current',
      btnSaveSinric: 'Save & Connect Sinric Pro',
      sinricLogsTitle: 'Latest Commands from Alexa+',
      sec4Title: '4. Local Player (VLC)',
      lblVlcPort: 'Local VLC HTTP port (127.0.0.1 only)',
      lblVlcPass: 'VLC HTTP password (stored encrypted with DPAPI)',
      lblSkipIntroSec: 'Seconds for "Skip intro" in local files',
      btnSaveVlc: 'Save VLC Settings',
      btnTestVlc: 'Test VLC Connection',
      sec5Title: '5. App & Website Shortcuts',
      sec5Help: 'Your phone can only launch items listed here (never arbitrary commands).',
      lblAppName: 'Button label',
      lblAppKind: 'Type',
      optKindUrl: 'Website (open in browser)',
      optKindApp: 'Installed app (.exe)',
      lblAppTarget: 'HTTPS URL or program path',
      lblAppIcon: 'Icon (emoji)',
      btnAddApp: 'Add Shortcut',
      thShortcut: 'Shortcut',
      thType: 'Type',
      thTarget: 'Target',
      sec6Title: '6. Custom Macros',
      sec6Help: 'Combine keyboard shortcuts, delays, and saved app shortcuts into one button on your phone.',
      lblMacroName: 'Macro Name',
      macroNamePlaceholder: 'e.g. Cinema Mode',
      lblMacroIcon: 'Icon',
      lblMacroSteps: 'Steps (separated by <code>;</code>: <code>combo:win,d</code>, <code>key:f11</code>, <code>delay:500</code>, <code>app:ID</code>)',
      btnAddMacro: 'Save Macro',
      thMacro: 'Macro',
      thSteps: 'Steps',
      sec7Title: '7. Security, Wi-Fi Network & Admin Mode',
      lblLocalHostOverride: 'Manual local IP (optional — leave blank to auto-detect)',
      localHostOverridePlaceholder: 'e.g. 192.168.1.50',
      lanSecurityNote: 'NetoRemote only accepts devices on the same Wi-Fi/local network. If your phone cannot open the address, make sure your Windows network is set to Private.',
      btnSaveSecurity: 'Save Network & Security',
      adminTitle: 'Control administrator windows (Off by default)',
      adminHelp: 'By default NetoRemote runs without administrator privileges. Enable this only if you need to control elevated windows (creates a scheduled task; launched apps remain standard; lock screen and UAC remain protected by Windows).',
      adminEnable: 'Enable admin mode',
      adminDisable: 'Disable admin mode',
      emptyDevices: 'No paired devices yet.',
      emptyExtensions: 'No paired extensions yet.',
      emptyApps: 'No shortcuts added yet.',
      emptyMacros: 'No macros configured yet.',
      emptySinricLogs: 'No commands received yet.',
      btnRevoke: 'Revoke',
      btnRemove: 'Remove',
      logRejected: 'Rejected',
      toastSessionExpired: 'Session expired. Open the panel again from the system tray icon.',
      toastDeviceRevoked: 'Device revoked.',
      toastExtRevoked: 'Extension revoked.',
      toastAppRemoved: 'Shortcut removed.',
      toastMacroRemoved: 'Macro removed.',
      toastPhoneCodeGen: 'New code generated (valid for 5 minutes).',
      toastExtCodeGen: 'Extension code generated!',
      toastSinricSaved: 'Sinric Pro settings saved securely (DPAPI).',
      toastVlcSaved: 'VLC settings saved!',
      toastVlcOk: 'VLC responded!',
      toastVlcFail: 'VLC did not respond.',
      toastAppAdded: 'Shortcut added!',
      toastMacroSaved: 'Macro saved!',
      toastSecuritySaved: 'Network and security settings saved!',
      toastUpdated: 'Updated.'
    }
  };

  let currentLang = localStorage.getItem(STORAGE_LANG) === 'en' ? 'en' : 'pt-BR';
  let lastDashboardData = null;
  let selectedPreviewHost = null;

  const $ = (id) => document.getElementById(id);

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
    document.title = t('docTitle');

    $('panelLangPt')?.classList.toggle('primary', currentLang !== 'en');
    $('panelLangEn')?.classList.toggle('primary', currentLang === 'en');

    document.querySelectorAll('[data-i18n]').forEach((el) => {
      el.textContent = t(el.dataset.i18n);
    });
    document.querySelectorAll('[data-i18n-html]').forEach((el) => {
      el.innerHTML = t(el.dataset.i18nHtml);
    });
    document.querySelectorAll('[data-i18n-placeholder]').forEach((el) => {
      el.placeholder = t(el.dataset.i18nPlaceholder);
    });

    if (lastDashboardData) {
      renderDashboardData(lastDashboardData);
    } else {
      $('statusSummary').textContent = t('loadingStatus');
    }
  }

  $('panelLangPt')?.addEventListener('click', () => applyLanguage('pt-BR', true));
  $('panelLangEn')?.addEventListener('click', () => applyLanguage('en', true));

  // Lê token de sessão da URL na abertura pela bandeja e limpa a barra de endereço
  const urlParams = new URLSearchParams(location.search);
  let sessionToken = urlParams.get('session') || sessionStorage.getItem('netoremote_panel_session') || '';
  if (urlParams.get('session')) {
    sessionStorage.setItem('netoremote_panel_session', sessionToken);
    history.replaceState({}, document.title, location.pathname + location.hash);
  }

  function showToast(msg) {
    const el = $('toast');
    el.textContent = msg;
    el.classList.remove('hidden');
    clearTimeout(el._t);
    el._t = setTimeout(() => el.classList.add('hidden'), 3000);
  }

  async function api(path, method = 'GET', body = null) {
    const headers = { 'X-Panel-Session': sessionToken };
    if (body !== null) headers['Content-Type'] = 'application/json';
    const res = await fetch(path, {
      method,
      headers,
      body: body !== null ? JSON.stringify(body) : undefined
    });
    if (res.status === 401 || res.status === 403) {
      showToast(t('toastSessionExpired'));
      throw new Error('Unauthorized');
    }
    return res.json();
  }

  function renderDashboardData(data) {
    lastDashboardData = data;
    $('statusSummary').textContent = t('statusSummary', {
      phonePort: data.phonePort,
      localPort: data.localPort,
      state: data.paused ? t('statePaused') : t('stateActive')
    });

    const lanBadge = $('lanBadge');
    lanBadge.textContent = data.lanConnected ? `Wi-Fi: ${data.localHost}:${data.phonePort}` : t('lanNotConnected');
    lanBadge.className = 'badge ' + (data.lanConnected ? 'badge-ok' : 'badge-warn');

    const sBadge = $('sinricBadge');
    sBadge.textContent = `Sinric: ${data.sinricStatus}`;
    sBadge.className = 'badge ' + (data.sinricConnected ? 'badge-ok' : 'badge-warn');

    const eBadge = $('extBadge');
    eBadge.textContent = data.extensionConnected ? t('extConnected') : t('extOffline');
    eBadge.className = 'badge ' + (data.extensionConnected ? 'badge-ok' : 'badge-warn');

    const availableIps = Array.isArray(data.availableLocalIps) ? data.availableLocalIps : [];
    const defaultHost = data.localHost || availableIps[0] || '127.0.0.1';
    if (!selectedPreviewHost || (availableIps.length && !availableIps.includes(selectedPreviewHost) && selectedPreviewHost !== data.localHost)) {
      selectedPreviewHost = defaultHost;
    }

    const ipPickerWrap = $('lanIpPickerWrap');
    const ipSelect = $('lanIpSelect');
    const pickerOptions = Array.from(new Set([data.localHost, ...availableIps].filter(Boolean)));
    if (pickerOptions.length > 1) {
      ipPickerWrap.style.display = 'block';
      ipSelect.innerHTML = '';
      pickerOptions.forEach((ip) => {
        const opt = document.createElement('option');
        opt.value = ip;
        opt.textContent = `http://${ip}:${data.phonePort}`;
        if (ip === selectedPreviewHost) opt.selected = true;
        ipSelect.appendChild(opt);
      });
    } else {
      ipPickerWrap.style.display = 'none';
    }

    const phoneUrl = `http://${selectedPreviewHost || defaultHost}:${data.phonePort}`;
    $('lanUrlText').textContent = phoneUrl;
    $('qrContainer').innerHTML = window.NetoQrSvg.renderSvg(phoneUrl, 200);

    $('localHostOverrideInput').value = data.localHostOverride || '';
    $('sinricDeviceId').value = data.sinricDeviceId || '';
    $('vlcPort').value = data.vlcPort || 8080;
    $('skipIntroSec').value = data.localSkipIntroSeconds || 85;
    $('btnToggleAdmin').textContent = data.adminControlEnabled ? t('adminDisable') : t('adminEnable');

    if (data.activePhoneCode) $('phoneCodeBox').textContent = data.activePhoneCode;
    if (data.activeExtCode) $('extCodeBox').textContent = data.activeExtCode;

    renderDevices(data.devices || []);
    renderExtensions(data.extensions || []);
    renderApps(data.apps || []);
    renderMacros(data.macros || []);
    renderSinricLogs(data.sinricCommands || []);
  }

  async function loadDashboard() {
    try {
      const data = await api('/api/admin/state');
      renderDashboardData(data);
    } catch {
      // erro já mostrado no toast
    }
  }

  function renderDevices(list) {
    const tbody = $('devicesTable');
    tbody.innerHTML = list.length ? '' : `<tr><td colspan="3" class="muted">${escapeHtml(t('emptyDevices'))}</td></tr>`;
    list.forEach((d) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(d.name)}</td><td>${new Date(d.pairedAtUtc).toLocaleString(currentLang)}</td><td><button class="danger" type="button">${escapeHtml(t('btnRevoke'))}</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/devices/${d.id}`, 'DELETE');
        showToast(t('toastDeviceRevoked'));
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderExtensions(list) {
    const tbody = $('extTable');
    tbody.innerHTML = list.length ? '' : `<tr><td colspan="3" class="muted">${escapeHtml(t('emptyExtensions'))}</td></tr>`;
    list.forEach((e) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(e.browserName)}</td><td>${new Date(e.pairedAtUtc).toLocaleString(currentLang)}</td><td><button class="danger" type="button">${escapeHtml(t('btnRevoke'))}</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/extensions/${e.id}`, 'DELETE');
        showToast(t('toastExtRevoked'));
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderApps(list) {
    const tbody = $('appsTable');
    tbody.innerHTML = list.length ? '' : `<tr><td colspan="4" class="muted">${escapeHtml(t('emptyApps'))}</td></tr>`;
    list.forEach((a) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(a.icon)} ${escapeHtml(a.name)}</td><td>${escapeHtml(a.kind)}</td><td>${escapeHtml(a.target)}</td><td><button class="danger" type="button">${escapeHtml(t('btnRemove'))}</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/apps/${a.id}`, 'DELETE');
        showToast(t('toastAppRemoved'));
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderMacros(list) {
    const tbody = $('macrosTable');
    tbody.innerHTML = list.length ? '' : `<tr><td colspan="3" class="muted">${escapeHtml(t('emptyMacros'))}</td></tr>`;
    list.forEach((m) => {
      const stepsStr = (m.steps || []).map((s) => `${s.type}:${s.value || s.delayMs}`).join(' → ');
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(m.icon)} ${escapeHtml(m.name)}</td><td>${escapeHtml(stepsStr)}</td><td><button class="danger" type="button">${escapeHtml(t('btnRemove'))}</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/macros/${m.id}`, 'DELETE');
        showToast(t('toastMacroRemoved'));
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderSinricLogs(logs) {
    const el = $('sinricLogs');
    if (!logs.length) {
      el.textContent = t('emptySinricLogs');
      return;
    }
    el.innerHTML = logs.slice().reverse().map((l) =>
      `<div>[${new Date(l.timestampUtc).toLocaleTimeString(currentLang)}] <strong>${escapeHtml(l.rawAction)}</strong> → ${escapeHtml(l.mappedAction)} (${l.accepted ? 'OK' : escapeHtml(t('logRejected'))}: ${escapeHtml(l.details || '')})</div>`
    ).join('');
  }

  function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  $('btnGenPhoneCode').addEventListener('click', async () => {
    const res = await api('/api/admin/pair-code', 'POST', { forExtension: false });
    $('phoneCodeBox').textContent = res.code;
    showToast(t('toastPhoneCodeGen'));
  });

  $('btnGenExtCode').addEventListener('click', async () => {
    const res = await api('/api/admin/pair-code', 'POST', { forExtension: true });
    $('extCodeBox').textContent = res.code;
    showToast(t('toastExtCodeGen'));
  });

  $('btnSaveSinric').addEventListener('click', async () => {
    await api('/api/admin/sinric', 'POST', {
      appKey: $('sinricAppKey').value,
      appSecret: $('sinricAppSecret').value,
      deviceId: $('sinricDeviceId').value
    });
    $('sinricAppKey').value = '';
    $('sinricAppSecret').value = '';
    showToast(t('toastSinricSaved'));
    loadDashboard();
  });

  $('btnSaveVlc').addEventListener('click', async () => {
    await api('/api/admin/vlc', 'POST', {
      httpPort: parseInt($('vlcPort').value, 10) || 8080,
      password: $('vlcPassword').value,
      skipIntroSeconds: parseInt($('skipIntroSec').value, 10) || 85
    });
    $('vlcPassword').value = '';
    showToast(t('toastVlcSaved'));
    loadDashboard();
  });

  $('btnTestVlc').addEventListener('click', async () => {
    const res = await api('/api/admin/vlc/test', 'POST');
    showToast(res.message || (res.ok ? t('toastVlcOk') : t('toastVlcFail')));
  });

  $('btnAddApp').addEventListener('click', async () => {
    await api('/api/admin/apps', 'POST', {
      name: $('appName').value.trim(),
      kind: $('appKind').value,
      target: $('appTarget').value.trim(),
      icon: $('appIcon').value.trim() || '🚀'
    });
    $('appName').value = '';
    $('appTarget').value = '';
    showToast(t('toastAppAdded'));
    loadDashboard();
  });

  $('btnAddMacro').addEventListener('click', async () => {
    const rawSteps = $('macroSteps').value.split(';').map((s) => s.trim()).filter(Boolean);
    const steps = rawSteps.map((part) => {
      const idx = part.indexOf(':');
      const type = idx > 0 ? part.slice(0, idx).trim().toLowerCase() : 'key';
      const val = idx > 0 ? part.slice(idx + 1).trim() : part;
      if (type === 'delay') return { type: 'delay', value: '', delayMs: parseInt(val, 10) || 300 };
      return { type, value: val, delayMs: 0 };
    });
    await api('/api/admin/macros', 'POST', {
      name: $('macroName').value.trim(),
      icon: $('macroIcon').value.trim() || '⚡',
      steps
    });
    $('macroName').value = '';
    $('macroSteps').value = '';
    showToast(t('toastMacroSaved'));
    loadDashboard();
  });

  $('lanIpSelect')?.addEventListener('change', (e) => {
    selectedPreviewHost = e.target.value;
    if (lastDashboardData) renderDashboardData(lastDashboardData);
  });

  $('btnSaveSecurity').addEventListener('click', async () => {
    selectedPreviewHost = null;
    await api('/api/admin/security', 'POST', {
      localHostOverride: $('localHostOverrideInput').value.trim()
    });
    showToast(t('toastSecuritySaved'));
    loadDashboard();
  });

  $('btnToggleAdmin').addEventListener('click', async () => {
    const res = await api('/api/admin/elevation-toggle', 'POST');
    showToast(res.message || t('toastUpdated'));
    loadDashboard();
  });

  applyLanguage(currentLang, false);
  loadDashboard();
  setInterval(loadDashboard, 10000);
})();
