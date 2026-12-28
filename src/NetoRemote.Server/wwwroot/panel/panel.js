(() => {
  'use strict';

  const $ = (id) => document.getElementById(id);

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
      showToast('Sessão expirada. Abra o painel novamente pelo ícone perto do relógio.');
      throw new Error('Unauthorized');
    }
    return res.json();
  }

  async function loadDashboard() {
    try {
      const data = await api('/api/admin/state');

      $('statusSummary').textContent = `Porta celular: ${data.phonePort} • Porta local: ${data.localPort} • ${data.paused ? 'PAUSADO' : 'ATIVO'}`;

      const tsBadge = $('tailscaleBadge');
      tsBadge.textContent = data.tailscaleConnected ? `Tailscale: ${data.tailscaleHost}` : 'Tailscale: não conectado';
      tsBadge.className = 'badge ' + (data.tailscaleConnected ? 'badge-ok' : 'badge-warn');

      const sBadge = $('sinricBadge');
      sBadge.textContent = `Sinric: ${data.sinricStatus}`;
      sBadge.className = 'badge ' + (data.sinricConnected ? 'badge-ok' : 'badge-warn');

      const eBadge = $('extBadge');
      eBadge.textContent = data.extensionConnected ? 'Extensão: conectada' : 'Extensão: offline';
      eBadge.className = 'badge ' + (data.extensionConnected ? 'badge-ok' : 'badge-warn');

      const phoneUrl = data.tailscaleHost ? `https://${data.tailscaleHost}` : `http://127.0.0.1:${data.phonePort}`;
      $('tailscaleUrlText').textContent = phoneUrl;
      $('qrContainer').innerHTML = window.NetoQrSvg.renderSvg(phoneUrl, 200);

      $('tailscaleHostInput').value = data.tailscaleHost || '';
      $('allowedTailscaleUser').value = data.allowedTailscaleUserLogin || '';
      $('sinricDeviceId').value = data.sinricDeviceId || '';
      $('vlcPort').value = data.vlcPort || 8080;
      $('skipIntroSec').value = data.localSkipIntroSeconds || 85;
      $('btnToggleAdmin').textContent = data.adminControlEnabled
        ? 'Desativar modo administrador'
        : 'Ativar modo administrador';

      if (data.activePhoneCode) $('phoneCodeBox').textContent = data.activePhoneCode;
      if (data.activeExtCode) $('extCodeBox').textContent = data.activeExtCode;

      renderDevices(data.devices || []);
      renderExtensions(data.extensions || []);
      renderApps(data.apps || []);
      renderMacros(data.macros || []);
      renderSinricLogs(data.sinricCommands || []);
    } catch {
      // erro já mostrado no toast
    }
  }

  function renderDevices(list) {
    const tbody = $('devicesTable');
    tbody.innerHTML = list.length ? '' : '<tr><td colspan="4" class="muted">Nenhum aparelho pareado ainda.</td></tr>';
    list.forEach((d) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(d.name)}</td><td>${escapeHtml(d.tailscaleUser || '-')}</td><td>${new Date(d.pairedAtUtc).toLocaleString()}</td><td><button class="danger" type="button">Revogar</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/devices/${d.id}`, 'DELETE');
        showToast('Aparelho revogado.');
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderExtensions(list) {
    const tbody = $('extTable');
    tbody.innerHTML = list.length ? '' : '<tr><td colspan="3" class="muted">Nenhuma extensão pareada ainda.</td></tr>';
    list.forEach((e) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(e.browserName)}</td><td>${new Date(e.pairedAtUtc).toLocaleString()}</td><td><button class="danger" type="button">Revogar</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/extensions/${e.id}`, 'DELETE');
        showToast('Extensão revogada.');
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderApps(list) {
    const tbody = $('appsTable');
    tbody.innerHTML = list.length ? '' : '<tr><td colspan="4" class="muted">Nenhum atalho cadastrado.</td></tr>';
    list.forEach((a) => {
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(a.icon)} ${escapeHtml(a.name)}</td><td>${escapeHtml(a.kind)}</td><td>${escapeHtml(a.target)}</td><td><button class="danger" type="button">Remover</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/apps/${a.id}`, 'DELETE');
        showToast('Atalho removido.');
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderMacros(list) {
    const tbody = $('macrosTable');
    tbody.innerHTML = list.length ? '' : '<tr><td colspan="3" class="muted">Nenhuma macro cadastrada.</td></tr>';
    list.forEach((m) => {
      const stepsStr = (m.steps || []).map((s) => `${s.type}:${s.value || s.delayMs}`).join(' → ');
      const tr = document.createElement('tr');
      tr.innerHTML = `<td>${escapeHtml(m.icon)} ${escapeHtml(m.name)}</td><td>${escapeHtml(stepsStr)}</td><td><button class="danger" type="button">Remover</button></td>`;
      tr.querySelector('button').addEventListener('click', async () => {
        await api(`/api/admin/macros/${m.id}`, 'DELETE');
        showToast('Macro removida.');
        loadDashboard();
      });
      tbody.appendChild(tr);
    });
  }

  function renderSinricLogs(logs) {
    const el = $('sinricLogs');
    if (!logs.length) {
      el.textContent = 'Nenhum comando recebido ainda.';
      return;
    }
    el.innerHTML = logs.slice().reverse().map((l) =>
      `<div>[${new Date(l.timestampUtc).toLocaleTimeString()}] <strong>${escapeHtml(l.rawAction)}</strong> → ${escapeHtml(l.mappedAction)} (${l.accepted ? 'OK' : 'Rejeitado'}: ${escapeHtml(l.details || '')})</div>`
    ).join('');
  }

  function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  $('btnGenPhoneCode').addEventListener('click', async () => {
    const res = await api('/api/admin/pair-code', 'POST', { forExtension: false });
    $('phoneCodeBox').textContent = res.code;
    showToast('Novo código gerado (válido por 5 minutos).');
  });

  $('btnGenExtCode').addEventListener('click', async () => {
    const res = await api('/api/admin/pair-code', 'POST', { forExtension: true });
    $('extCodeBox').textContent = res.code;
    showToast('Código para extensão gerado!');
  });

  $('btnSaveSinric').addEventListener('click', async () => {
    await api('/api/admin/sinric', 'POST', {
      appKey: $('sinricAppKey').value,
      appSecret: $('sinricAppSecret').value,
      deviceId: $('sinricDeviceId').value
    });
    $('sinricAppKey').value = '';
    $('sinricAppSecret').value = '';
    showToast('Configuração do Sinric Pro salva com segurança (DPAPI).');
    loadDashboard();
  });

  $('btnSaveVlc').addEventListener('click', async () => {
    await api('/api/admin/vlc', 'POST', {
      httpPort: parseInt($('vlcPort').value, 10) || 8080,
      password: $('vlcPassword').value,
      skipIntroSeconds: parseInt($('skipIntroSec').value, 10) || 85
    });
    $('vlcPassword').value = '';
    showToast('Configuração do VLC salva!');
    loadDashboard();
  });

  $('btnTestVlc').addEventListener('click', async () => {
    const res = await api('/api/admin/vlc/test', 'POST');
    showToast(res.message || (res.ok ? 'VLC respondeu!' : 'VLC não respondeu.'));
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
    showToast('Atalho adicionado!');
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
    showToast('Macro salva!');
    loadDashboard();
  });

  $('btnSaveSecurity').addEventListener('click', async () => {
    await api('/api/admin/security', 'POST', {
      tailscaleHost: $('tailscaleHostInput').value.trim(),
      allowedTailscaleUserLogin: $('allowedTailscaleUser').value.trim()
    });
    showToast('Configurações de rede e segurança salvas!');
    loadDashboard();
  });

  $('btnToggleAdmin').addEventListener('click', async () => {
    const res = await api('/api/admin/elevation-toggle', 'POST');
    showToast(res.message || 'Atualizado.');
    loadDashboard();
  });

  loadDashboard();
  setInterval(loadDashboard, 10000);
})();
