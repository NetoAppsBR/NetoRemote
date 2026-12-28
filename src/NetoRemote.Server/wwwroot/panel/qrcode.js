// Gerador de QR Code (Byte mode, ECC Level L, Versões 1-10) em JS puro sem dependências externas.
window.NetoQrSvg = (function () {
  'use strict';

  const EXP = new Uint8Array(512);
  const LOG = new Uint8Array(256);
  {
    let x = 1;
    for (let i = 0; i < 255; i++) {
      EXP[i] = x;
      LOG[x] = i;
      x = (x << 1) ^ (x & 0x80 ? 0x11d : 0);
    }
    for (let i = 255; i < 512; i++) EXP[i] = EXP[i - 255];
  }

  function gfMul(a, b) {
    return a === 0 || b === 0 ? 0 : EXP[LOG[a] + LOG[b]];
  }

  function rsGenerator(degree) {
    let poly = [1];
    for (let i = 0; i < degree; i++) {
      const next = new Array(poly.length + 1).fill(0);
      const factor = EXP[i];
      for (let j = 0; j < poly.length; j++) {
        next[j] ^= poly[j];
        next[j + 1] ^= gfMul(poly[j], factor);
      }
      poly = next;
    }
    return poly;
  }

  function rsEncode(data, ecLen) {
    const gen = rsGenerator(ecLen);
    const out = new Uint8Array(data.length + ecLen);
    out.set(data);
    for (let i = 0; i < data.length; i++) {
      const factor = out[i];
      if (factor !== 0) {
        for (let j = 0; j < gen.length; j++) {
          out[i + j] ^= gfMul(gen[j], factor);
        }
      }
    }
    return out.slice(data.length);
  }

  // [version, totalDataBytes, ecPerBlock, blocksGroup1, dataPerBlockG1, blocksGroup2, dataPerBlockG2, alignmentCoords]
  const VERSIONS = [
    null,
    [1, 19, 7, 1, 19, 0, 0, []],
    [2, 34, 10, 1, 34, 0, 0, [6, 18]],
    [3, 55, 15, 1, 55, 0, 0, [6, 22]],
    [4, 80, 20, 1, 80, 0, 0, [6, 26]],
    [5, 108, 26, 1, 108, 0, 0, [6, 30]],
    [6, 136, 18, 2, 68, 0, 0, [6, 34]],
    [7, 156, 20, 2, 78, 0, 0, [6, 22, 38]],
    [8, 194, 24, 2, 97, 0, 0, [6, 24, 42]],
    [9, 232, 30, 2, 116, 0, 0, [6, 26, 46]],
    [10, 274, 18, 2, 68, 2, 69, [6, 28, 50]]
  ];

  // Format bits para ECC L (01) + Mask 0 (000) -> 01000 com BCH(15,5) e XOR 101010000010010 = 0x77C4
  const FORMAT_L_MASK0 = 0x77C4;
  // Version info bits (versões 7-10)
  const VERSION_BITS = { 7: 0x07C94, 8: 0x085BC, 9: 0x09A99, 10: 0x0A4D3 };

  function renderSvg(text, sizePx = 220) {
    const bytes = new TextEncoder().encode(text);
    let spec = null;
    for (let v = 1; v <= 10; v++) {
      const cap = VERSIONS[v][1];
      const headerBytes = v < 10 ? 2 : 3;
      if (bytes.length + headerBytes <= cap) {
        spec = VERSIONS[v];
        break;
      }
    }
    if (!spec) return '<p>URL longa demais para QR Code.</p>';

    const [ver, totalData, ecLen, b1, d1, b2, d2, align] = spec;
    const bits = [];
    const pushBits = (val, len) => {
      for (let i = len - 1; i >= 0; i--) bits.push((val >> i) & 1);
    };

    pushBits(0b0100, 4); // Byte mode
    pushBits(bytes.length, ver < 10 ? 8 : 16);
    for (const b of bytes) pushBits(b, 8);
    for (let i = 0; i < 4 && bits.length < totalData * 8; i++) bits.push(0);
    while (bits.length % 8 !== 0) bits.push(0);

    const dataBytes = [];
    for (let i = 0; i < bits.length; i += 8) {
      let byte = 0;
      for (let j = 0; j < 8; j++) byte = (byte << 1) | bits[i + j];
      dataBytes.push(byte);
    }
    const pads = [0xec, 0x11];
    let padIdx = 0;
    while (dataBytes.length < totalData) {
      dataBytes.push(pads[padIdx++ % 2]);
    }

    // Divide em blocos e gera ECC
    const blocks = [];
    const ecBlocks = [];
    let offset = 0;
    for (let i = 0; i < b1; i++) {
      const slice = new Uint8Array(dataBytes.slice(offset, offset + d1));
      offset += d1;
      blocks.push(slice);
      ecBlocks.push(rsEncode(slice, ecLen));
    }
    for (let i = 0; i < b2; i++) {
      const slice = new Uint8Array(dataBytes.slice(offset, offset + d2));
      offset += d2;
      blocks.push(slice);
      ecBlocks.push(rsEncode(slice, ecLen));
    }

    const interleaved = [];
    const maxDataLen = Math.max(d1, d2);
    for (let i = 0; i < maxDataLen; i++) {
      for (const blk of blocks) if (i < blk.length) interleaved.push(blk[i]);
    }
    for (let i = 0; i < ecLen; i++) {
      for (const ec of ecBlocks) interleaved.push(ec[i]);
    }

    const n = ver * 4 + 17;
    const grid = Array.from({ length: n }, () => new Int8Array(n)); // 0 empty, 1 black, -1 white
    const isFunc = Array.from({ length: n }, () => new Uint8Array(n));

    const setMod = (r, c, dark, func = false) => {
      if (r < 0 || c < 0 || r >= n || c >= n) return;
      grid[r][c] = dark ? 1 : -1;
      if (func) isFunc[r][c] = 1;
    };

    const drawFinder = (r0, c0) => {
      for (let r = -1; r <= 7; r++) {
        for (let c = -1; c <= 7; c++) {
          const inBox = r >= 0 && r <= 6 && c >= 0 && c <= 6;
          const border = r === 0 || r === 6 || c === 0 || c === 6;
          const center = r >= 2 && r <= 4 && c >= 2 && c <= 4;
          setMod(r0 + r, c0 + c, inBox && (border || center), true);
        }
      }
    };
    drawFinder(0, 0);
    drawFinder(0, n - 7);
    drawFinder(n - 7, 0);

    // Alignment patterns
    for (const r of align) {
      for (const c of align) {
        if (isFunc[r][c]) continue;
        for (let dr = -2; dr <= 2; dr++) {
          for (let dc = -2; dc <= 2; dc++) {
            const dark = Math.max(Math.abs(dr), Math.abs(dc)) !== 1;
            setMod(r + dr, c + dc, dark, true);
          }
        }
      }
    }

    // Timing patterns
    for (let i = 8; i < n - 8; i++) {
      if (!isFunc[6][i]) setMod(6, i, i % 2 === 0, true);
      if (!isFunc[i][6]) setMod(i, 6, i % 2 === 0, true);
    }

    // Dark module + reserve format areas
    setMod(n - 8, 8, true, true);
    for (let i = 0; i < 9; i++) {
      if (i !== 6) { isFunc[8][i] = 1; isFunc[i][8] = 1; }
    }
    for (let i = 0; i < 8; i++) {
      isFunc[8][n - 1 - i] = 1;
      isFunc[n - 1 - i][8] = 1;
    }

    if (VERSION_BITS[ver]) {
      const vb = VERSION_BITS[ver];
      for (let i = 0; i < 18; i++) {
        const bit = ((vb >> i) & 1) === 1;
        const r = Math.floor(i / 3);
        const c = n - 11 + (i % 3);
        setMod(r, c, bit, true);
        setMod(c, r, bit, true);
      }
    }

    // Place data bits with Mask 0: (r + c) % 2 === 0
    const allBits = [];
    for (const byte of interleaved) {
      for (let i = 7; i >= 0; i--) allBits.push((byte >> i) & 1);
    }

    let bitIdx = 0;
    let upward = true;
    for (let col = n - 1; col > 0; col -= 2) {
      if (col === 6) col--;
      for (let step = 0; step < n; step++) {
        const row = upward ? n - 1 - step : step;
        for (let dx = 0; dx < 2; dx++) {
          const c = col - dx;
          if (isFunc[row][c]) continue;
          const rawBit = bitIdx < allBits.length ? allBits[bitIdx++] : 0;
          const masked = ((row + c) % 2 === 0) ? (rawBit ^ 1) : rawBit;
          setMod(row, c, masked === 1, false);
        }
      }
      upward = !upward;
    }

    // Write format info (ECC L, Mask 0) — MSB primeiro conforme ISO/IEC 18004
    for (let i = 0; i < 15; i++) {
      const bit = ((FORMAT_L_MASK0 >> (14 - i)) & 1) === 1;
      if (i < 6) setMod(8, i, bit, true);
      else if (i === 6) setMod(8, 7, bit, true);
      else if (i === 7) setMod(8, 8, bit, true);
      else if (i === 8) setMod(7, 8, bit, true);
      else setMod(14 - i, 8, bit, true);

      if (i < 7) setMod(n - 1 - i, 8, bit, true);
      else setMod(8, n - 15 + i, bit, true);
    }

    const quiet = 4;
    const total = n + quiet * 2;
    let rects = '';
    for (let r = 0; r < n; r++) {
      for (let c = 0; c < n; c++) {
        if (grid[r][c] === 1) {
          rects += `<rect x="${c + quiet}" y="${r + quiet}" width="1" height="1"/>`;
        }
      }
    }

    return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${total} ${total}" width="${sizePx}" height="${sizePx}" shape-rendering="crispEdges"><rect width="${total}" height="${total}" fill="#ffffff"/><g fill="#000000">${rects}</g></svg>`;
  }

  return { renderSvg };
})();
