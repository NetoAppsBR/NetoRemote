import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const extDir = path.resolve(import.meta.dirname, '..');
const helper = require(path.join(extDir, 'dom-helper.js'));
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

console.log(`\nTotal de testes da extensão: ${passed}/${passed} APROVADOS`);
