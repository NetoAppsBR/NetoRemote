// Service Worker Manifest V3 — conecta em ws://127.0.0.1:47801/ws/extension
// Sobrevive à suspensão do PC, fechamento do worker e reinício do servidor usando chrome.alarms + chrome.storage.local.

const DEFAULT_PORT = 47801;
const ALARM_KEEPALIVE = 'netoremote_keepalive';
const STORAGE_TOKEN = 'ext_token';
const STORAGE_PORT = 'local_port';
const STORAGE_TABS = 'detected_tabs';
const STORAGE_AUTOSKIP = 'auto_skip_settings';
const DEFAULT_AUTOSKIP = {
  autoSkipAd: true,
  autoSkipIntro: true,
  autoNextEpisode: true,
  autoStillWatching: true
};

let ws = null;
let isConnected = false;
let isAuthed = false;
let pingInterval = null;
let tabStates = new Map();
const adSkipInFlightByTab = new Set();

chrome.runtime.onInstalled.addListener(() => {
  chrome.alarms.create(ALARM_KEEPALIVE, { periodInMinutes: 0.5 });
  restoreAndConnect();
});

chrome.runtime.onStartup.addListener(() => {
  chrome.alarms.create(ALARM_KEEPALIVE, { periodInMinutes: 0.5 });
  restoreAndConnect();
});

chrome.alarms.onAlarm.addListener((alarm) => {
  if (alarm.name === ALARM_KEEPALIVE) {
    if (!ws || ws.readyState !== WebSocket.OPEN) {
      restoreAndConnect();
    } else if (isAuthed) {
      sendWs({ type: 'ping', ts: Date.now() });
    }
  }
});

async function restoreAndConnect() {
  const data = await chrome.storage.local.get([STORAGE_TOKEN, STORAGE_PORT, STORAGE_TABS]);
  if (Array.isArray(data[STORAGE_TABS])) {
    for (const item of data[STORAGE_TABS]) {
      if (item && typeof item.tabId === 'number') tabStates.set(item.tabId, item);
    }
  }
  if (!data[STORAGE_TOKEN]) return;
  connectWebSocket(data[STORAGE_TOKEN], data[STORAGE_PORT] || DEFAULT_PORT);
}

function connectWebSocket(token, port) {
  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) return;

  try {
    ws = new WebSocket(`ws://127.0.0.1:${port}/ws/extension`);
  } catch {
    isConnected = false;
    isAuthed = false;
    return;
  }

  ws.onopen = () => {
    isConnected = true;
    // Token SEMPRE na primeira mensagem, nunca na URL
    ws.send(JSON.stringify({ type: 'ext_auth', token }));

    clearInterval(pingInterval);
    pingInterval = setInterval(() => {
      if (ws && ws.readyState === WebSocket.OPEN && isAuthed) {
        sendWs({ type: 'ping', ts: Date.now() });
      }
    }, 20000);
  };

  ws.onmessage = async (ev) => {
    let msg;
    try { msg = JSON.parse(ev.data); } catch { return; }

    if (msg.type === 'auth_ok') {
      isAuthed = true;
      await refreshAllSupportedTabs();
      pushTabsToServer();
      return;
    }

    if (msg.type === 'auth_fail') {
      isAuthed = false;
      await chrome.storage.local.remove(STORAGE_TOKEN);
      try { ws.close(); } catch {}
      return;
    }

    if (msg.type === 'refresh_tabs') {
      await refreshAllSupportedTabs();
      pushTabsToServer();
      return;
    }

    if (msg.type === 'command' && msg.requestId) {
      const result = await handleServerCommand(msg.tabId, msg.action);
      sendWs({
        type: 'command_result',
        requestId: msg.requestId,
        ok: !!result.ok,
        message: result.message || '',
        needsServerKey: !!result.needsServerKey,
        needsServerFullscreenKey: !!result.needsServerFullscreenKey,
        key: result.key || ''
      });
    }
  };

  ws.onclose = () => {
    isConnected = false;
    isAuthed = false;
    clearInterval(pingInterval);
    ws = null;
  };

  ws.onerror = () => {
    isConnected = false;
    isAuthed = false;
  };
}

function sendWs(obj) {
  if (!ws || ws.readyState !== WebSocket.OPEN) return false;
  try {
    ws.send(JSON.stringify(obj));
    return true;
  } catch {
    return false;
  }
}

async function persistTabs() {
  await chrome.storage.local.set({ [STORAGE_TABS]: Array.from(tabStates.values()) });
}

function pushTabsToServer() {
  if (!isAuthed) return;
  sendWs({ type: 'tabs_update', tabs: Array.from(tabStates.values()) });
}

async function getTabFrameIds(tabId, preferredFrameId = null) {
  const ids = new Set();
  if (typeof preferredFrameId === 'number') ids.add(preferredFrameId);
  ids.add(0);

  if (chrome.webNavigation && typeof chrome.webNavigation.getAllFrames === 'function') {
    try {
      const frames = await chrome.webNavigation.getAllFrames({ tabId });
      for (const f of frames || []) {
        if (typeof f.frameId === 'number' && f.url && (f.url.startsWith('http://') || f.url.startsWith('https://'))) {
          ids.add(f.frameId);
        }
      }
    } catch {
      // Ignora se a aba não permitir leitura de frames
    }
  }
  return Array.from(ids);
}

function scoreSnapshot(snap) {
  if (!snap) return 0;
  let score = 0;
  if (snap.playing) score += 100;
  if (snap.adSkipAvailable) score += 50;
  if (snap.hasVideo) score += 20;
  if (snap.stillWatchingVisible) score += 10;
  return score;
}

function normalizeTitle(snap, tabTitle) {
  const t = (snap && snap.title ? String(snap.title) : '').trim();
  const fallback = (tabTitle || '').trim();
  if (!fallback) return t;
  if (!t || t === snap.site || /vilos|player|iframe/i.test(t)) {
    return fallback;
  }
  return t;
}

async function queryBestFrameInTab(tab) {
  const existing = tabStates.get(tab.id);
  const frameIds = await getTabFrameIds(tab.id, existing?.frameId ?? null);

  const results = await Promise.allSettled(
    frameIds.map(async (frameId) => {
      const res = await chrome.tabs.sendMessage(tab.id, { type: 'query_state' }, { frameId });
      return { frameId, snapshot: res && res.snapshot ? res.snapshot : null };
    })
  );

  let best = null;
  let bestScore = 0;
  for (const r of results) {
    if (r.status !== 'fulfilled' || !r.value.snapshot) continue;
    const s = scoreSnapshot(r.value.snapshot);
    if (s > bestScore) {
      bestScore = s;
      best = r.value;
    }
  }
  return best;
}

async function refreshAllSupportedTabs() {
  const tabs = await chrome.tabs.query({});
  const activeIds = new Set();

  for (const tab of tabs) {
    if (!tab.id || !tab.url || (!tab.url.startsWith('http://') && !tab.url.startsWith('https://'))) continue;
    try {
      const best = await queryBestFrameInTab(tab);
      if (best && best.snapshot && (best.snapshot.hasVideo || best.snapshot.adSkipAvailable || best.snapshot.stillWatchingVisible)) {
        activeIds.add(tab.id);
        tabStates.set(tab.id, {
          tabId: tab.id,
          windowId: tab.windowId,
          frameId: best.frameId,
          isFocused: !!tab.active,
          ...best.snapshot,
          title: normalizeTitle(best.snapshot, tab.title),
          updatedAtUtc: new Date().toISOString()
        });
      }
    } catch {
      // Aba sem content script suportado
    }
  }

  for (const existingId of Array.from(tabStates.keys())) {
    if (!activeIds.has(existingId)) tabStates.delete(existingId);
  }
  await persistTabs();
}

async function handleServerCommand(tabId, action) {
  try {
    const tab = await chrome.tabs.get(tabId);
    if (!tab) return { ok: false, message: 'Aba não existe mais.' };

    if (action === 'skip_ad') {
      return await performTrustedSkipAd(tabId);
    }

    const targetFrameId = tabStates.get(tabId)?.frameId ?? 0;
    if (action === 'fullscreen') {
      await chrome.windows.update(tab.windowId, { focused: true });
      await chrome.tabs.update(tabId, { active: true });
      const res = await chrome.tabs.sendMessage(tabId, { type: 'execute_action', action: 'fullscreen' }, { frameId: targetFrameId });
      return res || { ok: true, needsServerFullscreenKey: true, key: 'f', message: 'Aba focada.' };
    }

    const frameIds = await getTabFrameIds(tabId, targetFrameId);
    let lastRes = null;
    for (const fid of frameIds) {
      try {
        const res = await chrome.tabs.sendMessage(tabId, { type: 'execute_action', action }, { frameId: fid });
        if (res && res.ok) {
          if (res.needsServerKey) {
            await chrome.windows.update(tab.windowId, { focused: true });
            await chrome.tabs.update(tabId, { active: true });
          }
          return res;
        }
        if (res && !lastRes) lastRes = res;
      } catch {
        // Frame sem content script ou recarregando
      }
    }
    return lastRes || { ok: false, message: 'Sem resposta da aba.' };
  } catch (err) {
    return { ok: false, message: `Falha ao controlar aba: ${err?.message || 'aba fechada'}` };
  }
}

/**
 * Pular anúncio via chrome.debugger (Input.dispatchMouseEvent) para cliques confiáveis no YouTube:
 * 1) Só executa se o botão oficial estiver visível.
 * 2) Anexa o debugger, relê as coordenadas (o banner de depuração pode deslocar a página!).
 * 3) Envia clique real no centro do botão e desanexa imediatamente.
 * 4) Confirma se o botão sumiu.
 */
async function performTrustedSkipAd(tabId) {
  const preCheck = await chrome.tabs.sendMessage(tabId, { type: 'execute_action', action: 'get_skip_ad_rect' }, { frameId: 0 });
  if (!preCheck || !preCheck.visible) {
    return { ok: false, message: 'Botão de pular anúncio não está visível ainda.' };
  }

  const target = { tabId };
  let attached = false;
  try {
    await chrome.debugger.attach(target, '1.3');
    attached = true;

    // Aguarda um instante curto para o layout estabilizar após o banner de depuração aparecer
    await new Promise((r) => setTimeout(r, 120));

    // Relê a posição do botão DEPOIS de anexar o debugger
    const fresh = await chrome.tabs.sendMessage(tabId, { type: 'execute_action', action: 'get_skip_ad_rect' }, { frameId: 0 });
    if (!fresh || !fresh.visible || !fresh.rect) {
      return { ok: false, message: 'Botão de pular anúncio desapareceu antes do clique.' };
    }

    const { x, y } = fresh.rect;
    await chrome.debugger.sendCommand(target, 'Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
    await chrome.debugger.sendCommand(target, 'Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
    await chrome.debugger.sendCommand(target, 'Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: 1 });
  } catch (err) {
    return { ok: false, message: `Não foi possível pular anúncio: ${err?.message || 'erro no debugger'}` };
  } finally {
    if (attached) {
      try { await chrome.debugger.detach(target); } catch {}
    }
  }

  await new Promise((r) => setTimeout(r, 250));
  try {
    const after = await chrome.tabs.sendMessage(tabId, { type: 'execute_action', action: 'get_skip_ad_rect' }, { frameId: 0 });
    if (!after || !after.visible) {
      return { ok: true, message: 'Anúncio pulado!' };
    }
    return { ok: false, message: 'Clique enviado, mas o botão de anúncio continuou na tela.' };
  } catch (err) {
    return { ok: false, message: `Clique enviado, mas não consegui confirmar se o anúncio fechou (${err?.message || 'aba indisponível'}).` };
  }
}

chrome.tabs.onRemoved.addListener(async (tabId) => {
  if (tabStates.delete(tabId)) {
    await persistTabs();
    pushTabsToServer();
  }
});

chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (!msg || !msg.type) return;

  if (msg.type === 'tab_state' && sender.tab && sender.tab.id) {
    const frameId = typeof sender.frameId === 'number' ? sender.frameId : 0;
    const existing = tabStates.get(sender.tab.id);
    // Não deixa um frame com menos prioridade (ex.: sem vídeo) sobrescrever outro frame da mesma aba que tem vídeo tocando
    if (existing && existing.frameId !== frameId && scoreSnapshot(existing) > scoreSnapshot(msg.snapshot)) {
      return;
    }
    tabStates.set(sender.tab.id, {
      tabId: sender.tab.id,
      windowId: sender.tab.windowId,
      frameId,
      isFocused: !!sender.tab.active,
      ...msg.snapshot,
      title: normalizeTitle(msg.snapshot, sender.tab.title),
      updatedAtUtc: new Date().toISOString()
    });
    persistTabs();
    pushTabsToServer();
    return;
  }

  if (msg.type === 'auto_skip_ad' && sender.tab && sender.tab.id) {
    const tabId = sender.tab.id;
    if (adSkipInFlightByTab.has(tabId)) {
      sendResponse({ ok: false, message: 'Já existe uma tentativa em andamento.' });
      return;
    }
    adSkipInFlightByTab.add(tabId);
    performTrustedSkipAd(tabId)
      .then((res) => sendResponse(res))
      .catch((err) => sendResponse({ ok: false, message: err?.message || 'Erro ao pular anúncio.' }))
      .finally(() => adSkipInFlightByTab.delete(tabId));
    return true;
  }

  if (msg.type === 'popup_status') {
    chrome.storage.local.get([STORAGE_TOKEN, STORAGE_PORT, STORAGE_AUTOSKIP]).then((d) => {
      sendResponse({
        paired: !!d[STORAGE_TOKEN],
        connected: isConnected && isAuthed,
        port: d[STORAGE_PORT] || DEFAULT_PORT,
        tabs: Array.from(tabStates.values()),
        autoSkip: { ...DEFAULT_AUTOSKIP, ...(d[STORAGE_AUTOSKIP] || {}) }
      });
    });
    return true;
  }

  if (msg.type === 'popup_set_autoskip') {
    const nextSettings = {
      ...DEFAULT_AUTOSKIP,
      ...(msg.autoSkip || {})
    };
    chrome.storage.local.set({ [STORAGE_AUTOSKIP]: nextSettings }).then(() => {
      sendResponse({ ok: true, autoSkip: nextSettings });
    });
    return true;
  }

  if (msg.type === 'popup_pair') {
    const port = msg.port || DEFAULT_PORT;
    fetch(`http://127.0.0.1:${port}/api/extension/pair`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ code: msg.code, browserName: msg.browserName || 'Brave' })
    })
      .then((r) => r.json().then((body) => ({ ok: r.ok, body })))
      .then(async ({ ok, body }) => {
        if (!ok || !body.token) {
          sendResponse({ ok: false, error: body.error || 'Código inválido.' });
          return;
        }
        await chrome.storage.local.set({ [STORAGE_TOKEN]: body.token, [STORAGE_PORT]: port });
        connectWebSocket(body.token, port);
        sendResponse({ ok: true });
      })
      .catch(() => sendResponse({ ok: false, error: 'Servidor NetoRemote não encontrado em 127.0.0.1:' + port }));
    return true;
  }
});

chrome.alarms.create(ALARM_KEEPALIVE, { periodInMinutes: 0.5 });
restoreAndConnect();
