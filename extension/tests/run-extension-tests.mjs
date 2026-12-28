import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const extDir = path.resolve(import.meta.dirname, '..');
const helper = require(path.join(extDir, 'dom-helper.js'));
const extI18n = require(path.join(extDir, 'i18n.js'));
const selectors = JSON.parse(fs.readFileSync(path.join(extDir, 'selectors.json'), 'utf8'));
const manifest = JSON.parse(fs.readFileSync(path.join(extDir, 'manifest.json'), 'utf8'));

function makeMockElement({ tag = 'button', text = '', attrs = {}, rect = { left: 100, top: 200, width: 120, height: 40 }, visible = true, onClick = null } = {}) {
  const el = {
    tagName: tag.toUpperCase(),
    textContent: text,
    disabled: false,
    _visible: visible,
    getAttribute: (name) => attrs[name] ?? null,
    getBoundingClientRect: () => (el._visible ? rect : { left: 0, top: 0, width: 0, height: 0 }),
    click() {
      if (onClick) onClick({ isTrusted: false });
    },
    dispatchTrustedClick() {
      if (onClick) onClick({ isTrusted: true });
    }
  };
  return el;
}

function makeMockDoc({ title = 'Série S01E01', bySelector = {}, buttons = [], videos = [] } = {}) {
  return {
    title,
    querySelectorAll(sel) {
      if (sel === 'video') return videos;
      if (sel === 'button, [role="button"]') return buttons;
      return bySelector[sel] || [];
    }
  };
}

let passed = 0;
function test(name, fn) {
  fn();
  passed++;
  console.log(`PASSOU: ${name}`);
}

// 1. Verifica que o campo key do manifest produz o ID fixo esperado
test('Manifest V3 produz Extension ID determinístico igual ao servidor', () => {
  const der = Buffer.from(manifest.key, 'base64');
  const hash = crypto.createHash('sha256').update(der).digest();
  const alphabet = 'abcdefghijklmnop';
  let id = '';
  for (let i = 0; i < 16; i++) {
    id += alphabet[(hash[i] >> 4) & 15] + alphabet[hash[i] & 15];
  }
  assert.equal(id, 'gjlmoabciclopoecegbajjlhdobkapkd');
});

// 2. Ignora prévia automática sem som na página inicial
test('Ignora prévia automática muda na página inicial', () => {
  const mutedPreview = {
    paused: false,
    ended: false,
    muted: true,
    volume: 1,
    duration: 15,
    getBoundingClientRect: () => ({ left: 0, top: 0, width: 300, height: 180 })
  };
  const doc = makeMockDoc({ title: 'Netflix', videos: [mutedPreview] });
  const snap = helper.buildMediaSnapshot(doc, { hostname: 'www.netflix.com', pathname: '/browse' }, selectors, {});
  assert.equal(snap.site, 'netflix');
  assert.equal(snap.hasVideo, false);
  assert.equal(snap.playing, false);
  assert.equal(snap.hasAudio, false);
  assert.equal(snap.allowDirectCurrentTime, false);
});

// 3. Detecta vídeo real tocando com áudio + botão Pular Abertura na Netflix
test('Detecta vídeo real tocando e botão Pular Abertura na Netflix', () => {
  const realVideo = {
    paused: false,
    ended: false,
    muted: false,
    volume: 0.9,
    duration: 2800,
    getBoundingClientRect: () => ({ left: 0, top: 0, width: 1280, height: 720 })
  };
  const skipIntroBtn = makeMockElement({ text: 'Pular abertura', attrs: { 'data-uia': 'player-skip-intro' } });
  const doc = makeMockDoc({
    title: 'Minha Série — Netflix',
    videos: [realVideo],
    bySelector: { "button[data-uia='player-skip-intro']": [skipIntroBtn] },
    buttons: [skipIntroBtn]
  });

  const snap = helper.buildMediaSnapshot(doc, { hostname: 'www.netflix.com', pathname: '/watch/12345' }, selectors, {});
  assert.equal(snap.playing, true);
  assert.equal(snap.hasAudio, true);
  assert.equal(snap.allowDirectCurrentTime, false);

  const found = helper.findVisibleButton(doc, selectors.sites.netflix, 'skipIntro', {});
  assert.equal(found, skipIntroBtn);
});

// 4. Botão de Pular Anúncio no YouTube que ignora element.click() (isTrusted=false) e calcula centro para chrome.debugger
test('Botão Pular Anúncio ignora clique por script e expõe centro exato para chrome.debugger', () => {
  let adSkipped = false;
  const skipAdBtn = makeMockElement({
    text: 'Pular anúncio',
    rect: { left: 800, top: 500, width: 140, height: 44 },
    onClick: (ev) => {
      if (!ev.isTrusted) return; // Simula YouTube rejeitando element.click()
      adSkipped = true;
      skipAdBtn._visible = false;
    }
  });
  const doc = makeMockDoc({
    title: 'Vídeo — YouTube',
    bySelector: { '.ytp-skip-ad-button': [skipAdBtn] },
    buttons: [skipAdBtn]
  });

  const snap = helper.buildMediaSnapshot(doc, { hostname: 'www.youtube.com', pathname: '/watch' }, selectors, {});
  assert.equal(snap.adSkipAvailable, true);

  // Clique por script (não confiável) não deve funcionar
  skipAdBtn.click();
  assert.equal(adSkipped, false);
  assert.equal(helper.isElementVisible(skipAdBtn, {}), true);

  // Coordenadas centrais para chrome.debugger Input.dispatchMouseEvent
  const center = helper.getElementCenter(skipAdBtn);
  assert.deepEqual(center, { x: 870, y: 522, width: 140, height: 44 });

  // Clique confiável (simula Input.dispatchMouseEvent) pula o anúncio e faz o botão sumir
  skipAdBtn.dispatchTrustedClick();
  assert.equal(adSkipped, true);
  assert.equal(helper.isElementVisible(skipAdBtn, {}), false);
});

// 5. Fallback por texto PT-BR e EN funciona para Prime Video, Disney+ e Max
test('Fallback por texto PT-BR/EN funciona para Prime Video, Disney+ e Max', () => {
  const primeSkip = makeMockElement({ text: 'Pular abertura' });
  const docPrime = makeMockDoc({ buttons: [primeSkip] });
  assert.equal(helper.findVisibleButton(docPrime, selectors.sites.primevideo, 'skipIntro', {}), primeSkip);

  const disneyNext = makeMockElement({ text: 'Next Episode' });
  const docDisney = makeMockDoc({ buttons: [disneyNext] });
  assert.equal(helper.findVisibleButton(docDisney, selectors.sites.disneyplus, 'next', {}), disneyNext);

  const maxSkip = makeMockElement({ text: 'Skip Recap' });
  const docMax = makeMockDoc({ buttons: [maxSkip] });
  assert.equal(helper.findVisibleButton(docMax, selectors.sites.max, 'skipIntro', {}), maxSkip);
});

// 6. Auto-skip de anúncio dispara imediatamente quando liberado e respeita cooldown
test('Auto-skip de anúncio dispara imediatamente e evita disparos duplicados', () => {
  const ctrl = helper.createAutoSkipController({ countdownDelaySeconds: 5, adCooldownMs: 4000 });
  const adBtn = makeMockElement({ text: 'Pular anúncio' });
  const settings = { autoSkipAd: true, autoSkipIntro: false, autoNextEpisode: false, autoStillWatching: false };

  const first = ctrl.evaluate({ settings, siteKey: 'youtube', href: 'https://www.youtube.com/watch?v=1', adBtn, nowMs: 10000 });
  assert.equal(first.length, 1);
  assert.equal(first[0].type, 'trigger_skip_ad');

  // Enquanto estiver em andamento, não dispara de novo
  const whileInFlight = ctrl.evaluate({ settings, siteKey: 'youtube', href: 'https://www.youtube.com/watch?v=1', adBtn, nowMs: 10500 });
  assert.equal(whileInFlight.length, 0);

  // Mesmo após finalizar, respeita cooldown de 4s
  ctrl.finishAdAttempt();
  const inCooldown = ctrl.evaluate({ settings, siteKey: 'youtube', href: 'https://www.youtube.com/watch?v=1', adBtn, nowMs: 12000 });
  assert.equal(inCooldown.length, 0);

  // Após cooldown, permite nova tentativa se o botão ainda existir
  const afterCooldown = ctrl.evaluate({ settings, siteKey: 'youtube', href: 'https://www.youtube.com/watch?v=1', adBtn, nowMs: 15000 });
  assert.equal(afterCooldown.length, 1);
  assert.equal(afterCooldown[0].type, 'trigger_skip_ad');
});

// 7. Auto-skip de abertura faz contagem de 5s e executa ao zerar; se cancelar, não reabre
test('Auto-skip de abertura conta 5s, executa ao zerar e respeita Cancelar', () => {
  const ctrl = helper.createAutoSkipController({ countdownDelaySeconds: 5 });
  const introBtn = makeMockElement({ text: 'Pular abertura' });
  const settings = { autoSkipAd: false, autoSkipIntro: true, autoNextEpisode: true, autoStillWatching: false };
  const href = 'https://www.netflix.com/watch/999';

  const start = ctrl.evaluate({ settings, siteKey: 'netflix', href, introBtn, nowMs: 1000 });
  assert.equal(start.length, 1);
  assert.equal(start[0].type, 'start_countdown');
  assert.equal(start[0].seconds, 5);

  // Cancela no meio da contagem
  assert.equal(ctrl.cancelCountdown(href, 2000), true);
  assert.equal(ctrl.getActiveCountdown(), null);

  // Não deve reabrir para a mesma abertura
  const again = ctrl.evaluate({ settings, siteKey: 'netflix', href, introBtn, nowMs: 3000 });
  assert.equal(again.length, 0);

  // Em outro episódio, conta 5 -> 4 -> 3 -> 2 -> 1 -> executa
  const introBtn2 = makeMockElement({ text: 'Pular abertura' });
  const href2 = 'https://www.netflix.com/watch/1000';
  ctrl.evaluate({ settings, siteKey: 'netflix', href: href2, introBtn: introBtn2, nowMs: 4000 });
  assert.equal(ctrl.tickCountdown(true, href2, 5000).seconds, 4);
  assert.equal(ctrl.tickCountdown(true, href2, 6000).seconds, 3);
  assert.equal(ctrl.tickCountdown(true, href2, 7000).seconds, 2);
  assert.equal(ctrl.tickCountdown(true, href2, 8000).seconds, 1);
  const exec = ctrl.tickCountdown(true, href2, 9000);
  assert.equal(exec.type, 'execute_countdown');
  assert.equal(exec.btn, introBtn2);
});

// 8. Próximo episódio automático usa nextEpisodeCard (nunca dispara no botão fixo do YouTube) e confirma Ainda está assistindo
test('Próximo episódio automático ignora YouTube e confirma Ainda está assistindo', () => {
  assert.equal(selectors.sites.youtube.selectors.nextEpisodeCard, undefined);
  assert.ok(selectors.sites.netflix.selectors.nextEpisodeCard.length > 0);
  assert.ok(selectors.sites.primevideo.selectors.nextEpisodeCard.length > 0);
  assert.ok(selectors.sites.disneyplus.selectors.nextEpisodeCard.length > 0);
  assert.ok(selectors.sites.max.selectors.nextEpisodeCard.length > 0);

  const ctrl = helper.createAutoSkipController({ countdownDelaySeconds: 5 });
  const nextBtn = makeMockElement({ text: 'Próximo episódio' });
  const stillBtn = makeMockElement({ text: 'Continuar assistindo' });
  const settings = { autoSkipAd: true, autoSkipIntro: true, autoNextEpisode: true, autoStillWatching: true };

  const actions = ctrl.evaluate({
    settings,
    siteKey: 'netflix',
    href: 'https://www.netflix.com/watch/2000',
    nextBtn,
    stillWatchingBtn: stillBtn,
    nowMs: 10000
  });
  assert.ok(actions.some((a) => a.type === 'trigger_still_watching'));
  assert.ok(actions.some((a) => a.type === 'start_countdown' && a.kind === 'next'));
});

// 9. Crunchyroll (inclusive iframe static.crunchyroll.com) detecta vídeo e botão Pular abertura
test('Crunchyroll (incluindo iframe Vilos) detecta vídeo e botão Pular abertura', () => {
  const realVideo = {
    paused: false,
    ended: false,
    muted: false,
    volume: 1,
    duration: 1420,
    getBoundingClientRect: () => ({ left: 0, top: 0, width: 1280, height: 720 })
  };
  const skipBtn = makeMockElement({ tag: 'div', text: 'Pular abertura', attrs: { 'data-testid': 'skipButton', role: 'button' } });
  const doc = makeMockDoc({
    title: 'Vilos Player',
    videos: [realVideo],
    bySelector: { "[data-testid='skipButton']": [skipBtn] },
    buttons: [skipBtn]
  });

  const snap = helper.buildMediaSnapshot(doc, { hostname: 'static.crunchyroll.com', pathname: '/vilos-v2/web/vilos/player.html' }, selectors, {});
  assert.equal(snap.site, 'crunchyroll');
  assert.equal(snap.hasVideo, true);
  assert.equal(snap.playing, true);

  const resolved = helper.resolveSite(doc, { hostname: 'static.crunchyroll.com', pathname: '/vilos-v2/web/vilos/player.html' }, selectors, {});
  assert.equal(resolved.siteKey, 'crunchyroll');
  assert.equal(resolved.isGeneric, false);
  assert.equal(helper.findVisibleButton(doc, resolved.siteDef, 'skipIntro', {}), skipBtn);
});

// 10. Site de mídia genérico com vídeo detecta Pular abertura, mas site comum sem vídeo é ignorado
test('Site de mídia genérico com vídeo funciona e site comum sem vídeo é ignorado', () => {
  const realVideo = {
    paused: false,
    ended: false,
    muted: false,
    volume: 0.8,
    duration: 1500,
    getBoundingClientRect: () => ({ left: 0, top: 0, width: 1000, height: 560 })
  };
  const genericSkip = makeMockElement({ text: 'Skip Intro' });
  const videoDoc = makeMockDoc({
    title: 'Episódio 1 — AnimeSite',
    videos: [realVideo],
    buttons: [genericSkip]
  });

  const snap = helper.buildMediaSnapshot(videoDoc, { hostname: 'www.meuanime.com', pathname: '/ep/1' }, selectors, {});
  assert.equal(snap.site, 'meuanime.com');
  assert.equal(snap.playing, true);

  const resolved = helper.resolveSite(videoDoc, { hostname: 'www.meuanime.com', pathname: '/ep/1' }, selectors, {});
  assert.equal(resolved.isGeneric, true);
  assert.equal(helper.findVisibleButton(videoDoc, resolved.siteDef, 'skipIntro', {}), genericSkip);

  // Página comum sem vídeo (ex.: notícia/busca) deve retornar null
  const textOnlyDoc = makeMockDoc({ title: 'Notícias', videos: [], buttons: [genericSkip] });
  assert.equal(helper.buildMediaSnapshot(textOnlyDoc, { hostname: 'www.noticias.com', pathname: '/' }, selectors, {}), null);
});

// 11. Detecta botão de pular créditos/abertura esmaecido (opacity: 0 em janela sem foco), mas ignora display: none
test('Detecta botão esmaecido (opacity: 0) para auto-skip sem disparar em display: none', () => {
  const fadedCredits = makeMockElement({
    tag: 'div',
    text: 'Pular créditos',
    attrs: { 'data-testid': 'skipButton', role: 'button' }
  });
  const hiddenDummy = makeMockElement({
    tag: 'button',
    text: 'Pular abertura',
    attrs: { 'data-testid': 'skip-button' }
  });

  const mockWin = {
    getComputedStyle(el) {
      if (el === fadedCredits) return { display: 'flex', visibility: 'visible', opacity: '0' };
      if (el === hiddenDummy) return { display: 'none', visibility: 'hidden', opacity: '0' };
      return { display: 'block', visibility: 'visible', opacity: '1' };
    }
  };

  const docFaded = makeMockDoc({
    bySelector: { "[data-testid='skipButton']": [fadedCredits] },
    buttons: [fadedCredits]
  });
  assert.equal(helper.findVisibleButton(docFaded, selectors.sites.crunchyroll, 'skipIntro', mockWin), null);
  assert.equal(helper.findAutoSkipButton(docFaded, selectors.sites.crunchyroll, 'skipIntro', mockWin), fadedCredits);

  const docNone = makeMockDoc({
    bySelector: { "[data-testid='skip-button']": [hiddenDummy] },
    buttons: [hiddenDummy]
  });
  assert.equal(helper.findAutoSkipButton(docNone, selectors.sites.crunchyroll, 'skipIntro', mockWin), null);
});

// 12. Tolerância de sumiço temporário (~4s no Crunchyroll): pede wake_and_wait e conclui o clique ao acordar
test('Contagem segura sumiço temporário do botão (wake_and_wait) e executa ao voltar', () => {
  const ctrl = helper.createAutoSkipController({ countdownDelaySeconds: 5, missingGraceTicks: 2 });
  const skipCredits = makeMockElement({ text: 'Pular créditos' });
  const settings = { autoSkipAd: false, autoSkipIntro: true, autoNextEpisode: true, autoStillWatching: false };
  const href = 'https://www.crunchyroll.com/watch/EP1';

  ctrl.evaluate({ settings, siteKey: 'crunchyroll', href, introBtn: skipCredits, nowMs: 1000 });
  assert.equal(ctrl.tickCountdown(true, href, 2000).seconds, 4);
  assert.equal(ctrl.tickCountdown(true, href, 3000).seconds, 3);
  assert.equal(ctrl.tickCountdown(true, href, 4000).seconds, 2);

  // Botão some temporariamente por inatividade no 4º segundo -> deve pedir wake_and_wait em vez de cancelar
  const wake1 = ctrl.tickCountdown(false, href, 5000);
  assert.equal(wake1.type, 'wake_and_wait');
  assert.equal(wake1.seconds, 2);

  // Acordou e voltou -> continua até zerar e executa
  assert.equal(ctrl.tickCountdown(true, href, 6000).seconds, 1);
  const exec = ctrl.tickCountdown(true, href, 7000);
  assert.equal(exec.type, 'execute_countdown');
  assert.equal(exec.btn, skipCredits);

  // Se sumir de vez (mais que missingGraceTicks), aí sim encerra a contagem
  const skipCredits2 = makeMockElement({ text: 'Pular créditos' });
  const href2 = 'https://www.crunchyroll.com/watch/EP2';
  ctrl.evaluate({ settings, siteKey: 'crunchyroll', href: href2, introBtn: skipCredits2, nowMs: 10000 });
  assert.equal(ctrl.tickCountdown(false, href2, 11000).type, 'wake_and_wait');
  assert.equal(ctrl.tickCountdown(false, href2, 12000).type, 'wake_and_wait');
  assert.equal(ctrl.tickCountdown(false, href2, 13000).type, 'hide_countdown');
});

// =========================================================================
// Suíte de testes do background.js e popup.js (Modo 2 Partes / Opcional)
// =========================================================================

const backgroundSource = fs.readFileSync(path.join(extDir, 'background.js'), 'utf8');
const popupSource = fs.readFileSync(path.join(extDir, 'popup.js'), 'utf8');
const popupHtmlSource = fs.readFileSync(path.join(extDir, 'popup.html'), 'utf8');

function flushMicrotasks(ticks = 6) {
  let p = Promise.resolve();
  for (let i = 0; i < ticks; i++) p = p.then(() => {});
  return p;
}

function createBackgroundHarness({
  initialStorage = {},
  fetchImpl = null,
  sendMessageTabImpl = null,
  onStorageGet = null,
  onStorageSet = null
} = {}) {
  const storage = { ...initialStorage };
  const alarmCreated = [];
  const alarmCleared = [];
  const wsInstances = [];
  const debuggerCalls = [];
  const clearedIntervals = [];
  const listeners = { onInstalled: [], onStartup: [], onAlarm: [], onMessage: [], onRemoved: [] };

  class MockWebSocket {
    static CONNECTING = 0;
    static OPEN = 1;
    static CLOSING = 2;
    static CLOSED = 3;
    constructor(url) {
      this.url = url;
      this.readyState = MockWebSocket.CONNECTING;
      this.sent = [];
      this.closed = false;
      this.onopen = null;
      this.onmessage = null;
      this.onclose = null;
      this.onerror = null;
      wsInstances.push(this);
    }
    send(data) {
      this.sent.push(JSON.parse(data));
    }
    close() {
      this.closed = true;
      this.readyState = MockWebSocket.CLOSED;
      if (this.onclose) this.onclose();
    }
    triggerOpen() {
      this.readyState = MockWebSocket.OPEN;
      if (this.onopen) this.onopen();
    }
    triggerMessage(obj) {
      if (this.onmessage) return this.onmessage({ data: JSON.stringify(obj) });
    }
  }

  const chromeMock = {
    storage: {
      local: {
        async get(keys) {
          if (onStorageGet) await onStorageGet(keys);
          const out = {};
          const list = Array.isArray(keys) ? keys : [keys];
          for (const k of list) {
            if (Object.prototype.hasOwnProperty.call(storage, k)) out[k] = storage[k];
          }
          return out;
        },
        async set(obj) {
          if (onStorageSet) await onStorageSet(obj);
          Object.assign(storage, obj);
        },
        async remove(key) {
          delete storage[key];
        }
      }
    },
    alarms: {
      create(name, info) { alarmCreated.push({ name, info }); },
      clear(name) { alarmCleared.push(name); },
      onAlarm: { addListener(fn) { listeners.onAlarm.push(fn); } }
    },
    runtime: {
      onInstalled: { addListener(fn) { listeners.onInstalled.push(fn); } },
      onStartup: { addListener(fn) { listeners.onStartup.push(fn); } },
      onMessage: { addListener(fn) { listeners.onMessage.push(fn); } }
    },
    tabs: {
      onRemoved: { addListener(fn) { listeners.onRemoved.push(fn); } },
      async query() { return []; },
      async get(id) { return { id, windowId: 1, active: true }; },
      async update() {},
      async sendMessage(tabId, msg, opts) {
        if (sendMessageTabImpl) return sendMessageTabImpl(tabId, msg, opts);
        return null;
      }
    },
    windows: { async update() {} },
    webNavigation: { async getAllFrames() { return []; } },
    debugger: {
      async attach(target, version) { debuggerCalls.push({ op: 'attach', target, version }); },
      async sendCommand(target, method, params) { debuggerCalls.push({ op: 'cmd', target, method, params }); },
      async detach(target) { debuggerCalls.push({ op: 'detach', target }); }
    }
  };

  const timers = [];
  const context = vm.createContext({
    chrome: chromeMock,
    WebSocket: MockWebSocket,
    fetch: fetchImpl || (async () => ({ ok: false, json: async () => ({ error: 'not mocked' }) })),
    setInterval(fn) { const id = timers.length + 1; timers.push(id); return id; },
    clearInterval(id) { if (id) clearedIntervals.push(id); },
    setTimeout(fn) { fn(); return 0; },
    clearTimeout() {},
    Date,
    Map,
    Set,
    Array,
    Promise,
    JSON,
    String,
    Boolean,
    console
  });

  vm.runInContext(backgroundSource, context, { filename: 'background.js' });

  function sendRuntimeMessage(msg, sender = {}) {
    return new Promise((resolve) => {
      let resolved = false;
      const done = (res) => { if (!resolved) { resolved = true; resolve(res); } };
      for (const fn of listeners.onMessage) {
        const ret = fn(msg, sender, done);
        if (ret !== true && !resolved) done(undefined);
      }
    });
  }

  return { storage, alarmCreated, alarmCleared, wsInstances, debuggerCalls, clearedIntervals, listeners, sendRuntimeMessage };
}

async function testAsync(name, fn) {
  await fn();
  passed++;
  console.log(`PASSOU: ${name}`);
}

await (async () => {
  // 13. Instalação limpa: controle remoto desligado por padrão, sem WS e sem alarme
  await testAsync('Instalação limpa inicia com controle remoto desligado, 0 WS e 0 alarmes', async () => {
    const h = createBackgroundHarness();
    await flushMicrotasks();

    assert.equal(h.wsInstances.length, 0);
    assert.equal(h.alarmCreated.length, 0);
    assert.ok(h.alarmCleared.includes('netoremote_keepalive'));

    const status = await h.sendRuntimeMessage({ type: 'popup_status' });
    assert.equal(status.remoteControlEnabled, false);
    assert.equal(status.paired, false);
    assert.equal(status.connected, false);
  });

  // 14. Alarme disparado com controle desligado (mesmo com token salvo) limpa alarme e não abre WS
  await testAsync('Alarme keepalive com controle desligado não conecta e limpa alarme', async () => {
    const h = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-salvo', remote_control_enabled: false }
    });
    await flushMicrotasks();
    h.alarmCleared.length = 0;

    for (const fn of h.listeners.onAlarm) {
      await fn({ name: 'netoremote_keepalive' });
    }
    await flushMicrotasks();

    assert.equal(h.wsInstances.length, 0);
    assert.equal(h.alarmCreated.length, 0);
    assert.ok(h.alarmCleared.includes('netoremote_keepalive'));
  });

  // 15. Migração automática de usuário já pareado (sem remote_control_enabled salvo)
  await testAsync('Usuário já pareado mantém controle remoto ligado automaticamente e conecta', async () => {
    const h = createBackgroundHarness({ initialStorage: { ext_token: 'tok-neto-123' } });
    await flushMicrotasks();

    assert.equal(h.storage.remote_control_enabled, true);
    assert.equal(h.alarmCreated.length, 1);
    assert.equal(h.wsInstances.length, 1);

    h.wsInstances[0].triggerOpen();
    assert.deepEqual(h.wsInstances[0].sent[0], { type: 'ext_auth', token: 'tok-neto-123' });

    await h.wsInstances[0].triggerMessage({ type: 'auth_ok' });
    const status = await h.sendRuntimeMessage({ type: 'popup_status' });
    assert.equal(status.remoteControlEnabled, true);
    assert.equal(status.paired, true);
    assert.equal(status.connected, true);
  });

  // 16 e 17. Desligar e religar chavinha preserva ext_token e reconecta sem novo pareamento
  await testAsync('Desligar chavinha fecha WS preservando token; religar reconecta automaticamente', async () => {
    const h = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-preservado', remote_control_enabled: true }
    });
    await flushMicrotasks();
    const ws1 = h.wsInstances[0];
    ws1.triggerOpen();
    await ws1.triggerMessage({ type: 'auth_ok' });

    // Desliga
    const offRes = await h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: false });
    assert.equal(offRes.ok, true);
    assert.equal(offRes.remoteControlEnabled, false);
    assert.equal(offRes.paired, true);
    assert.equal(ws1.closed, true);
    assert.ok(h.clearedIntervals.length > 0);
    assert.equal(h.storage.ext_token, 'tok-preservado');
    assert.ok(h.alarmCleared.includes('netoremote_keepalive'));

    // tab_state com controle desligado não envia nada no WS
    const sentCountBefore = ws1.sent.length;
    await h.sendRuntimeMessage(
      { type: 'tab_state', snapshot: { site: 'youtube', playing: true, hasVideo: true, title: 'Video' } },
      { tab: { id: 10, windowId: 1, active: true, title: 'Video' }, frameId: 0 }
    );
    assert.equal(ws1.sent.length, sentCountBefore);

    // Religa -> reconecta usando o token preservado
    const onRes = await h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: true });
    assert.equal(onRes.ok, true);
    assert.equal(onRes.remoteControlEnabled, true);
    assert.equal(h.wsInstances.length, 2);
    h.wsInstances[1].triggerOpen();
    assert.deepEqual(h.wsInstances[1].sent[0], { type: 'ext_auth', token: 'tok-preservado' });
  });

  // 18. Ligar chavinha sem token salvo não abre WS e informa falta parear
  await testAsync('Ligar chavinha sem token salvo não abre WS e mantém estado pronto para parear', async () => {
    const h = createBackgroundHarness();
    await flushMicrotasks();

    const res = await h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: true });
    assert.equal(res.ok, true);
    assert.equal(res.remoteControlEnabled, true);
    assert.equal(res.paired, false);
    assert.equal(h.wsInstances.length, 0);
  });

  // 19. Race condition em CONNECTING: desligar antes do onopen fecha sem mandar ext_auth
  await testAsync('Desligar durante CONNECTING fecha socket sem enviar ext_auth e bloqueia comandos', async () => {
    const h = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-race', remote_control_enabled: true }
    });
    await flushMicrotasks();
    const ws1 = h.wsInstances[0];
    assert.equal(ws1.readyState, 0); // CONNECTING

    await h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: false });
    assert.equal(ws1.closed, true);
    // Mesmo se um onopen ou command tardio fosse disparado, não deve mandar ext_auth nem command_result
    ws1.triggerOpen();
    await ws1.triggerMessage({ type: 'command', requestId: 'r1', tabId: 1, action: 'play' });
    assert.equal(ws1.sent.length, 0);
  });

  // 20. auth_fail remove ext_token mas mantém remote_control_enabled = true
  await testAsync('auth_fail remove token expirado mas mantém chavinha de controle remoto ligada', async () => {
    const h = createBackgroundHarness({ initialStorage: { ext_token: 'tok-invalido' } });
    await flushMicrotasks();
    const ws1 = h.wsInstances[0];
    ws1.triggerOpen();
    await ws1.triggerMessage({ type: 'auth_fail' });

    assert.equal(h.storage.ext_token, undefined);
    assert.equal(h.storage.remote_control_enabled, true);
    assert.equal(ws1.closed, true);
  });

  // 21. Parte 1 (auto_skip_ad) funciona 100% com controle remoto desligado
  await testAsync('Pulo automático de anúncio (Parte 1) funciona com controle remoto desligado', async () => {
    let checks = 0;
    const h = createBackgroundHarness({
      sendMessageTabImpl: async (_tabId, msg) => {
        if (msg.action === 'get_skip_ad_rect') {
          checks++;
          if (checks <= 2) return { ok: true, visible: true, rect: { x: 850, y: 510 } };
          return { ok: false, visible: false };
        }
        return null;
      }
    });
    await flushMicrotasks();

    const res = await h.sendRuntimeMessage({ type: 'auto_skip_ad' }, { tab: { id: 7 } });
    assert.equal(res.ok, true);
    assert.equal(h.wsInstances.length, 0);
    assert.ok(h.debuggerCalls.some((c) => c.op === 'attach'));
    assert.ok(h.debuggerCalls.some((c) => c.op === 'cmd' && c.method === 'Input.dispatchMouseEvent'));
    assert.ok(h.debuggerCalls.some((c) => c.op === 'detach'));
  });

  // 22. popup_pair salva token + remote_control_enabled = true e conecta
  await testAsync('Pareamento ativa controle remoto, salva token e abre WebSocket', async () => {
    const h = createBackgroundHarness({
      fetchImpl: async () => ({ ok: true, json: async () => ({ token: 'tok-novo' }) })
    });
    await flushMicrotasks();

    const res = await h.sendRuntimeMessage({ type: 'popup_pair', code: '123456', browserName: 'Brave' });
    assert.equal(res.ok, true);
    assert.equal(h.storage.ext_token, 'tok-novo');
    assert.equal(h.storage.remote_control_enabled, true);
    assert.equal(h.wsInstances.length, 1);
  });

  // 23. popup.html e popup.js renderizam os 4 estados corretamente sem flash vermelho
  await testAsync('Popup inicia sem flash vermelho e alterna corretamente os 4 estados visuais', async () => {
    // Verifica que o HTML inicial já vem seguro (dot ok e remoteDetails hidden)
    assert.ok(popupHtmlSource.includes('id="dot" class="dot ok"'));
    assert.ok(popupHtmlSource.includes('id="remoteDetails" class="hidden"'));

    const makeEl = (id, initClasses = []) => {
      const classes = new Set(initClasses);
      const listeners = {};
      return {
        id,
        checked: false,
        value: '',
        placeholder: '',
        textContent: '',
        innerHTML: '',
        className: initClasses.join(' '),
        classList: {
          add(c) { classes.add(c); },
          remove(c) { classes.delete(c); },
          toggle(c, force) { if (force === undefined) { if (classes.has(c)) classes.delete(c); else classes.add(c); } else if (force) classes.add(c); else classes.delete(c); },
          contains(c) { return classes.has(c); }
        },
        addEventListener(ev, fn) { (listeners[ev] ||= []).push(fn); },
        trigger(ev) { for (const fn of listeners[ev] || []) fn(); }
      };
    };

    const elements = {
      dot: makeEl('dot', ['dot', 'ok']),
      statusText: makeEl('statusText'),
      remoteDetails: makeEl('remoteDetails', ['hidden']),
      pairSection: makeEl('pairSection'),
      showRepairBtn: makeEl('showRepairBtn', ['hidden']),
      pairMsg: makeEl('pairMsg'),
      tabsBox: makeEl('tabsBox'),
      codeInput: makeEl('codeInput'),
      optSkipAd: makeEl('optSkipAd'),
      optSkipIntro: makeEl('optSkipIntro'),
      optNextEpisode: makeEl('optNextEpisode'),
      optStillWatching: makeEl('optStillWatching'),
      optRemoteControl: makeEl('optRemoteControl'),
      pairBtn: makeEl('pairBtn'),
      langPtBtn: makeEl('langPtBtn', ['lang-btn', 'active']),
      langEnBtn: makeEl('langEnBtn', ['lang-btn']),
      secAutoSkip: makeEl('secAutoSkip'),
      secRemote: makeEl('secRemote'),
      remoteNote: makeEl('remoteNote')
    };

    const popupStorage = {};
    let currentStatus = {
      remoteControlEnabled: false,
      paired: false,
      connected: false,
      tabs: [],
      autoSkip: { autoSkipAd: true, autoSkipIntro: true, autoNextEpisode: true, autoStillWatching: true }
    };

    const ctx = vm.createContext({
      document: { documentElement: { lang: 'pt-BR' }, getElementById: (id) => elements[id] || null },
      navigator: { userAgent: 'Chrome', brave: {} },
      NetoI18n: extI18n,
      chrome: {
        storage: {
          local: {
            get(_keys, cb) { if (cb) cb(popupStorage); },
            set(obj) { Object.assign(popupStorage, obj); }
          }
        },
        runtime: {
          lastError: null,
          sendMessage(msg, cb) {
            if (msg.type === 'popup_status' && cb) cb(currentStatus);
            if (msg.type === 'popup_set_remote_control' && cb) {
              currentStatus = { ...currentStatus, remoteControlEnabled: !!msg.enabled };
              cb({ ok: true, ...currentStatus });
            }
          }
        }
      },
      setTimeout() { return 1; },
      clearTimeout() {}
    });

    vm.runInContext(popupSource, ctx, { filename: 'popup.js' });

    // Estado 1: Desligado (Parte 1 pura) — padrão PT-BR
    assert.equal(elements.dot.className, 'dot ok');
    assert.equal(elements.statusText.textContent, 'Pulo automático ativo');
    assert.equal(elements.remoteDetails.classList.contains('hidden'), true);
    assert.equal(elements.optRemoteControl.checked, false);

    // Troca para Inglês (EN) e confere textos + persistência
    elements.langEnBtn.trigger('click');
    assert.equal(popupStorage.ui_language, 'en');
    assert.equal(elements.statusText.textContent, 'Auto-skip active');
    assert.equal(elements.secAutoSkip.textContent, 'Auto-Skip');
    assert.equal(elements.secRemote.textContent, 'Remote Control (Optional)');

    // Volta para Português (PT-BR)
    elements.langPtBtn.trigger('click');
    assert.equal(popupStorage.ui_language, 'pt-BR');
    assert.equal(elements.statusText.textContent, 'Pulo automático ativo');

    // Estado 2: Ligado, sem parear
    elements.optRemoteControl.checked = true;
    elements.optRemoteControl.trigger('change');
    assert.equal(elements.dot.className, 'dot warn');
    assert.equal(elements.statusText.textContent, 'Controle remoto: falta parear');
    assert.equal(elements.remoteDetails.classList.contains('hidden'), false);
    assert.equal(elements.pairSection.classList.contains('hidden'), false);

    // Estado 3: Ligado, pareado, aguardando PC
    currentStatus = { ...currentStatus, remoteControlEnabled: true, paired: true, connected: false };
    elements.optRemoteControl.trigger('change');
    assert.equal(elements.dot.className, 'dot warn');
    assert.equal(elements.statusText.textContent, 'Pareado (aguardando aplicativo no PC)');
    assert.equal(elements.pairSection.classList.contains('hidden'), true);
    assert.equal(elements.showRepairBtn.classList.contains('hidden'), false);

    // Estado 4: Ligado e conectado
    currentStatus = { ...currentStatus, remoteControlEnabled: true, paired: true, connected: true };
    elements.optRemoteControl.trigger('change');
    assert.equal(elements.dot.className, 'dot ok');
    assert.equal(elements.statusText.textContent, 'Conectado ao NetoRemote');
    assert.equal(elements.remoteDetails.classList.contains('hidden'), false);
  });

  // 23b. Dicionário i18n da extensão tem 100% das chaves em PT-BR e EN + manifest v1.1.2
  await testAsync('Dicionário i18n tem paridade completa PT-BR/EN e manifest está em v1.1.2', async () => {
    assert.equal(manifest.version, '1.1.2');
    assert.ok(manifest.content_scripts[0].js.includes('i18n.js'));
    const ptKeys = Object.keys(extI18n.STRINGS['pt-BR']).sort();
    const enKeys = Object.keys(extI18n.STRINGS.en).sort();
    assert.deepEqual(enKeys, ptKeys);
    assert.equal(extI18n.normalizeLang(undefined), 'pt-BR');
    assert.equal(extI18n.t('en', 'bannerIn', { label: 'Skipping intro', seconds: 5 }), 'Skipping intro in 5s');
    assert.equal(extI18n.t('pt-BR', 'bannerIn', { label: 'Pulando abertura', seconds: 5 }), 'Pulando abertura em 5s');
  });

  // 24. Corrida restoreAndConnect() pendente + usuário clica para LIGAR
  await testAsync('Corrida restoreAndConnect pendente + ligar chavinha não sobrescreve para desligado', async () => {
    let releaseFirstGet;
    let getCount = 0;
    const h = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-corrida', remote_control_enabled: false },
      onStorageGet: () => {
        getCount++;
        if (getCount === 1) return new Promise((r) => { releaseFirstGet = r; });
      }
    });
    // Boot está pausado esperando o primeiro storage.get (que vai retornar false)
    const onPromise = h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: true });
    await flushMicrotasks();
    // Libera o restoreAndConnect antigo agora
    releaseFirstGet();
    const res = await onPromise;
    await flushMicrotasks();

    assert.equal(res.remoteControlEnabled, true);
    assert.equal(h.storage.remote_control_enabled, true);
    assert.equal(h.wsInstances.length, 1);
  });

  // 25. Alternância rápida ON -> OFF não recria alarme nem abre WS após desligar
  await testAsync('Alternância rápida ON -> OFF não recria alarme nem abre WS', async () => {
    let releaseFirstSet;
    let setCount = 0;
    const h = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-rapido', remote_control_enabled: false },
      onStorageSet: () => {
        setCount++;
        if (setCount === 1) return new Promise((r) => { releaseFirstSet = r; });
      }
    });
    await flushMicrotasks();
    h.alarmCreated.length = 0;

    const pOn = h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: true });
    const pOff = h.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: false });
    releaseFirstSet();
    await Promise.all([pOn, pOff]);
    await flushMicrotasks();

    assert.equal(h.wsInstances.length, 0);
    assert.equal(h.alarmCreated.length, 0);
  });

  // 26. popup_pair: desligar durante fetch cancela ativação; reparear estando aberto troca o socket
  await testAsync('Pareamento cancelado ao desligar durante fetch e repareamento limpa socket antigo', async () => {
    let releaseFetch;
    const h1 = createBackgroundHarness({
      initialStorage: { remote_control_enabled: true },
      fetchImpl: () => new Promise((r) => {
        releaseFetch = () => r({ ok: true, json: async () => ({ token: 'tok-tardio' }) });
      })
    });
    await flushMicrotasks();

    const pairPromise = h1.sendRuntimeMessage({ type: 'popup_pair', code: '123456', browserName: 'Brave' });
    await h1.sendRuntimeMessage({ type: 'popup_set_remote_control', enabled: false });
    releaseFetch();
    const pairRes = await pairPromise;
    await flushMicrotasks();

    assert.equal(pairRes.ok, false);
    assert.equal(h1.storage.remote_control_enabled, false);
    assert.equal(h1.wsInstances.length, 0);

    // Repareamento estando conectado fecha socket antigo e abre novo com token novo
    const h2 = createBackgroundHarness({
      initialStorage: { ext_token: 'tok-antigo', remote_control_enabled: true },
      fetchImpl: async () => ({ ok: true, json: async () => ({ token: 'tok-repareado' }) })
    });
    await flushMicrotasks();
    const oldWs = h2.wsInstances[0];
    oldWs.triggerOpen();

    const repairRes = await h2.sendRuntimeMessage({ type: 'popup_pair', code: '654321', browserName: 'Brave' });
    assert.equal(repairRes.ok, true);
    assert.equal(oldWs.closed, true);
    assert.equal(h2.wsInstances.length, 2);
    h2.wsInstances[1].triggerOpen();
    assert.deepEqual(h2.wsInstances[1].sent[0], { type: 'ext_auth', token: 'tok-repareado' });
  });

  console.log(`\nTotal de testes da extensão: ${passed}/${passed} APROVADOS`);
})();
