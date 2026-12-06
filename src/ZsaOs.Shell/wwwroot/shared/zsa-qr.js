/**
 * ZSA OS 9.4.0 — 100% Offline Standalone QR Code Generator (zsa-qr.js)
 * ISO/IEC 18004 compliant: Byte mode, ECC Level M, Versions 1–10 (up to 213 UTF-8 bytes),
 * Reed-Solomon GF(256) error correction, Version Info (V7–V10), 8-mask penalty scoring,
 * and crisp single-path SVG / data:image/svg+xml output (ZERO network requests).
 */
(function (root) {
  'use strict';

  // ISO/IEC 18004 Table 9 (ECC Level M) & Annex E alignment coordinates, Versions 1–10
  const VERSION_SPECS = [
    null,
    { ver: 1,  dataCw: 16,  ecPerBlock: 10, g1Blocks: 1, g1Cw: 16, g2Blocks: 0, g2Cw: 0,  align: [] },
    { ver: 2,  dataCw: 28,  ecPerBlock: 16, g1Blocks: 1, g1Cw: 28, g2Blocks: 0, g2Cw: 0,  align: [6, 18] },
    { ver: 3,  dataCw: 44,  ecPerBlock: 26, g1Blocks: 1, g1Cw: 44, g2Blocks: 0, g2Cw: 0,  align: [6, 22] },
    { ver: 4,  dataCw: 64,  ecPerBlock: 18, g1Blocks: 2, g1Cw: 32, g2Blocks: 0, g2Cw: 0,  align: [6, 26] },
    { ver: 5,  dataCw: 86,  ecPerBlock: 24, g1Blocks: 2, g1Cw: 43, g2Blocks: 0, g2Cw: 0,  align: [6, 30] },
    { ver: 6,  dataCw: 108, ecPerBlock: 16, g1Blocks: 4, g1Cw: 27, g2Blocks: 0, g2Cw: 0,  align: [6, 34] },
    { ver: 7,  dataCw: 124, ecPerBlock: 18, g1Blocks: 4, g1Cw: 31, g2Blocks: 0, g2Cw: 0,  align: [6, 22, 38] },
    { ver: 8,  dataCw: 154, ecPerBlock: 22, g1Blocks: 2, g1Cw: 38, g2Blocks: 2, g2Cw: 39, align: [6, 24, 42] },
    { ver: 9,  dataCw: 182, ecPerBlock: 22, g1Blocks: 3, g1Cw: 36, g2Blocks: 2, g2Cw: 37, align: [6, 26, 46] },
    { ver: 10, dataCw: 216, ecPerBlock: 26, g1Blocks: 4, g1Cw: 43, g2Blocks: 1, g2Cw: 44, align: [6, 28, 50] }
  ];

  // GF(256) tables with primitive polynomial 0x11D (x^8 + x^4 + x^3 + x^2 + 1)
  const GF_EXP = new Uint8Array(512);
  const GF_LOG = new Uint8Array(256);
  (function initGaloisField() {
    let x = 1;
    for (let i = 0; i < 255; i++) {
      GF_EXP[i] = x;
      GF_LOG[x] = i;
      x <<= 1;
      if (x & 0x100) x ^= 0x11D;
    }
    for (let i = 255; i < 512; i++) {
      GF_EXP[i] = GF_EXP[i - 255];
    }
  })();

  function gfMul(a, b) {
    if (a === 0 || b === 0) return 0;
    return GF_EXP[GF_LOG[a] + GF_LOG[b]];
  }

  function rsGeneratorPoly(degree) {
    let poly = [1];
    for (let i = 0; i < degree; i++) {
      const next = new Array(poly.length + 1).fill(0);
      const factor = GF_EXP[i];
      for (let j = 0; j < poly.length; j++) {
        next[j] ^= poly[j];
        next[j + 1] ^= gfMul(poly[j], factor);
      }
      poly = next;
    }
    return poly;
  }

  function rsComputeEcBytes(data, ecCount) {
    const gen = rsGeneratorPoly(ecCount);
    const rem = new Uint8Array(ecCount);
    for (let i = 0; i < data.length; i++) {
      const factor = data[i] ^ rem[0];
      for (let j = 0; j < ecCount - 1; j++) {
        rem[j] = rem[j + 1] ^ gfMul(gen[j + 1], factor);
      }
      rem[ecCount - 1] = gfMul(gen[ecCount], factor);
    }
    return rem;
  }

  function utf8Bytes(str) {
    const text = String(str == null ? '' : str);
    if (typeof TextEncoder !== 'undefined') {
      return Array.from(new TextEncoder().encode(text));
    }
    const out = [];
    for (let i = 0; i < text.length; i++) {
      let cp = text.charCodeAt(i);
      if (cp >= 0xD800 && cp <= 0xDBFF && i + 1 < text.length) {
        const lo = text.charCodeAt(i + 1);
        if (lo >= 0xDC00 && lo <= 0xDFFF) {
          cp = ((cp - 0xD800) << 10) + (lo - 0xDC00) + 0x10000;
          i++;
        }
      }
      if (cp < 0x80) {
        out.push(cp);
      } else if (cp < 0x800) {
        out.push(0xC0 | (cp >> 6), 0x80 | (cp & 0x3F));
      } else if (cp < 0x10000) {
        out.push(0xE0 | (cp >> 12), 0x80 | ((cp >> 6) & 0x3F), 0x80 | (cp & 0x3F));
      } else {
        out.push(
          0xF0 | (cp >> 18),
          0x80 | ((cp >> 12) & 0x3F),
          0x80 | ((cp >> 6) & 0x3F),
          0x80 | (cp & 0x3F)
        );
      }
    }
    return out;
  }

  function pickVersionSpec(byteCount) {
    for (let v = 1; v <= 10; v++) {
      const spec = VERSION_SPECS[v];
      const countBits = v <= 9 ? 8 : 16;
      const totalDataBits = spec.dataCw * 8;
      if (4 + countBits + byteCount * 8 <= totalDataBits) {
        return spec;
      }
    }
    throw new Error('ZsaQr: input exceeds Version 10 ECC-M capacity (213 bytes).');
  }

  function buildDataCodewords(bytes, spec) {
    const bits = [];
    const pushBits = (val, len) => {
      for (let i = len - 1; i >= 0; i--) {
        bits.push((val >>> i) & 1);
      }
    };

    const countBits = spec.ver <= 9 ? 8 : 16;
    const capacityBits = spec.dataCw * 8;

    // Byte mode indicator (0100) + length + payload bytes
    pushBits(0b0100, 4);
    pushBits(bytes.length, countBits);
    for (let i = 0; i < bytes.length; i++) {
      pushBits(bytes[i], 8);
    }

    // Terminator (up to 4 zero bits)
    const termLen = Math.min(4, capacityBits - bits.length);
    pushBits(0, termLen);

    // Pad to byte boundary
    while (bits.length % 8 !== 0) {
      bits.push(0);
    }

    // Pack bits into bytes
    const codewords = [];
    for (let i = 0; i < bits.length; i += 8) {
      let b = 0;
      for (let j = 0; j < 8; j++) {
        b = (b << 1) | bits[i + j];
      }
      codewords.push(b);
    }

    // Pad bytes 0xEC, 0x11
    let padToggle = 0;
    while (codewords.length < spec.dataCw) {
      codewords.push(padToggle === 0 ? 0xEC : 0x11);
      padToggle ^= 1;
    }
    return codewords;
  }

  function interleaveCodewords(dataCodewords, spec) {
    const dataBlocks = [];
    const ecBlocks = [];
    let offset = 0;

    for (let b = 0; b < spec.g1Blocks; b++) {
      const slice = dataCodewords.slice(offset, offset + spec.g1Cw);
      offset += spec.g1Cw;
      dataBlocks.push(slice);
      ecBlocks.push(rsComputeEcBytes(slice, spec.ecPerBlock));
    }
    for (let b = 0; b < spec.g2Blocks; b++) {
      const slice = dataCodewords.slice(offset, offset + spec.g2Cw);
      offset += spec.g2Cw;
      dataBlocks.push(slice);
      ecBlocks.push(rsComputeEcBytes(slice, spec.ecPerBlock));
    }

    const result = [];
    const maxDataCw = Math.max(spec.g1Cw, spec.g2Cw);
    for (let i = 0; i < maxDataCw; i++) {
      for (let b = 0; b < dataBlocks.length; b++) {
        if (i < dataBlocks[b].length) {
          result.push(dataBlocks[b][i]);
        }
      }
    }
    for (let i = 0; i < spec.ecPerBlock; i++) {
      for (let b = 0; b < ecBlocks.length; b++) {
        result.push(ecBlocks[b][i]);
      }
    }
    return result;
  }

  function computeFormatBits(mask) {
    // ECC Level M format indicator = 00
    const data = (0b00 << 3) | (mask & 7);
    let rem = data << 10;
    for (let i = 14; i >= 10; i--) {
      if ((rem >>> i) & 1) {
        rem ^= (0x537 << (i - 10));
      }
    }
    return ((data << 10) | rem) ^ 0x5412;
  }

  function computeVersionBits(ver) {
    let rem = ver << 12;
    for (let i = 17; i >= 12; i--) {
      if ((rem >>> i) & 1) {
        rem ^= (0x1F25 << (i - 12));
      }
    }
    return (ver << 12) | rem;
  }

  function createBaseMatrix(spec) {
    const size = spec.ver * 4 + 17;
    const modules = Array.from({ length: size }, () => new Uint8Array(size));
    const isFunc = Array.from({ length: size }, () => new Uint8Array(size));

    const setFunc = (r, c, dark) => {
      if (r >= 0 && r < size && c >= 0 && c < size) {
        modules[r][c] = dark ? 1 : 0;
        isFunc[r][c] = 1;
      }
    };

    // Finder patterns (7x7) + 1-module white separator
    const drawFinder = (top, left) => {
      for (let dr = -1; dr <= 7; dr++) {
        for (let dc = -1; dc <= 7; dc++) {
          const r = top + dr;
          const c = left + dc;
          if (r < 0 || r >= size || c < 0 || c >= size) continue;
          const isSep = dr === -1 || dr === 7 || dc === -1 || dc === 7;
          const isBorder = dr === 0 || dr === 6 || dc === 0 || dc === 6;
          const isCenter = dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4;
          setFunc(r, c, !isSep && (isBorder || isCenter));
        }
      }
    };
    drawFinder(0, 0);
    drawFinder(0, size - 7);
    drawFinder(size - 7, 0);

    // Timing patterns
    for (let i = 8; i < size - 8; i++) {
      setFunc(6, i, i % 2 === 0);
      setFunc(i, 6, i % 2 === 0);
    }

    // Alignment patterns
    const coords = spec.align;
    for (let i = 0; i < coords.length; i++) {
      for (let j = 0; j < coords.length; j++) {
        const cr = coords[i];
        const cc = coords[j];
        // Skip overlaps with the 3 finder patterns
        if ((cr <= 8 && cc <= 8) || (cr <= 8 && cc >= size - 9) || (cr >= size - 9 && cc <= 8)) {
          continue;
        }
        for (let dr = -2; dr <= 2; dr++) {
          for (let dc = -2; dc <= 2; dc++) {
            const dist = Math.max(Math.abs(dr), Math.abs(dc));
            setFunc(cr + dr, cc + dc, dist !== 1);
          }
        }
      }
    }

    // Reserve Format Info areas (written later per mask)
    for (let i = 0; i <= 8; i++) {
      if (i !== 6) {
        setFunc(8, i, false);
        setFunc(i, 8, false);
      }
    }
    for (let i = 0; i < 8; i++) {
      setFunc(8, size - 1 - i, false);
    }
    for (let i = 0; i < 7; i++) {
      setFunc(size - 1 - i, 8, false);
    }

    // Dark module (always dark at (4*ver + 9, 8) = (size - 8, 8))
    setFunc(size - 8, 8, true);

    // Version Information (Versions 7–10)
    if (spec.ver >= 7) {
      const vBits = computeVersionBits(spec.ver);
      for (let i = 0; i < 18; i++) {
        const bit = ((vBits >>> i) & 1) === 1;
        const a = size - 11 + (i % 3);
        const b = Math.floor(i / 3);
        setFunc(a, b, bit);
        setFunc(b, a, bit);
      }
    }

    return { size, modules, isFunc };
  }

  function placeDataBits(matrix, finalCodewords) {
    const { size, modules, isFunc } = matrix;
    const totalBits = finalCodewords.length * 8;
    let bitIdx = 0;
    let upward = true;

    for (let right = size - 1; right >= 1; right -= 2) {
      if (right === 6) right = 5; // Skip vertical timing column
      for (let step = 0; step < size; step++) {
        const r = upward ? (size - 1 - step) : step;
        for (let dx = 0; dx < 2; dx++) {
          const c = right - dx;
          if (isFunc[r][c]) continue;
          let dark = 0;
          if (bitIdx < totalBits) {
            const cw = finalCodewords[bitIdx >>> 3];
            dark = (cw >>> (7 - (bitIdx & 7))) & 1;
            bitIdx++;
          }
          modules[r][c] = dark;
        }
      }
      upward = !upward;
    }
  }

  function writeFormatBits(modules, size, mask) {
    const fBits = computeFormatBits(mask);
    const bit = (i) => (fBits >>> i) & 1;

    // Copy 1 (around top-left finder)
    const c1Coords = [
      [8, 0], [8, 1], [8, 2], [8, 3], [8, 4], [8, 5], [8, 7], [8, 8],
      [7, 8], [5, 8], [4, 8], [3, 8], [2, 8], [1, 8], [0, 8]
    ];
    for (let i = 0; i < 15; i++) {
      const [r, c] = c1Coords[i];
      modules[r][c] = bit(14 - i);
    }

    // Copy 2 (bottom-left vertical & top-right horizontal)
    for (let i = 0; i < 7; i++) {
      modules[size - 1 - i][8] = bit(14 - i);
    }
    for (let i = 0; i < 8; i++) {
      modules[8][size - 8 + i] = bit(7 - i);
    }
  }

  function maskCondition(mask, r, c) {
    switch (mask) {
      case 0: return ((r + c) & 1) === 0;
      case 1: return (r & 1) === 0;
      case 2: return (c % 3) === 0;
      case 3: return ((r + c) % 3) === 0;
      case 4: return (((r >>> 1) + Math.floor(c / 3)) & 1) === 0;
      case 5: return ((r * c) % 2) + ((r * c) % 3) === 0;
      case 6: return ((((r * c) % 2) + ((r * c) % 3)) & 1) === 0;
      case 7: return ((((r + c) % 2) + ((r * c) % 3)) & 1) === 0;
      default: return false;
    }
  }

  function computePenalty(modules, size) {
    let penalty = 0;

    // Rule 1: 5+ consecutive same-color modules in rows & columns
    for (let r = 0; r < size; r++) {
      let runColor = modules[r][0];
      let runLen = 1;
      for (let c = 1; c < size; c++) {
        if (modules[r][c] === runColor) {
          runLen++;
        } else {
          if (runLen >= 5) penalty += 3 + (runLen - 5);
          runColor = modules[r][c];
          runLen = 1;
        }
      }
      if (runLen >= 5) penalty += 3 + (runLen - 5);
    }
    for (let c = 0; c < size; c++) {
      let runColor = modules[0][c];
      let runLen = 1;
      for (let r = 1; r < size; r++) {
        if (modules[r][c] === runColor) {
          runLen++;
        } else {
          if (runLen >= 5) penalty += 3 + (runLen - 5);
          runColor = modules[r][c];
          runLen = 1;
        }
      }
      if (runLen >= 5) penalty += 3 + (runLen - 5);
    }

    // Rule 2: 2x2 same-color blocks
    for (let r = 0; r < size - 1; r++) {
      for (let c = 0; c < size - 1; c++) {
        const v = modules[r][c];
        if (v === modules[r][c + 1] && v === modules[r + 1][c] && v === modules[r + 1][c + 1]) {
          penalty += 3;
        }
      }
    }

    // Rule 3: Finder-like 1:1:3:1:1 patterns with 4 light modules on either side
    const matchesPattern = (arr) => {
      let count = 0;
      for (let i = 0; i <= arr.length - 11; i++) {
        const a = arr[i] === 1 && arr[i + 1] === 0 && arr[i + 2] === 1 && arr[i + 3] === 1 &&
          arr[i + 4] === 1 && arr[i + 5] === 0 && arr[i + 6] === 1 &&
          arr[i + 7] === 0 && arr[i + 8] === 0 && arr[i + 9] === 0 && arr[i + 10] === 0;
        const b = arr[i] === 0 && arr[i + 1] === 0 && arr[i + 2] === 0 && arr[i + 3] === 0 &&
          arr[i + 4] === 1 && arr[i + 5] === 0 && arr[i + 6] === 1 &&
          arr[i + 7] === 1 && arr[i + 8] === 1 && arr[i + 9] === 0 && arr[i + 10] === 1;
        if (a || b) count++;
      }
      return count;
    };
    const colBuf = new Uint8Array(size);
    for (let r = 0; r < size; r++) {
      penalty += matchesPattern(modules[r]) * 40;
    }
    for (let c = 0; c < size; c++) {
      for (let r = 0; r < size; r++) colBuf[r] = modules[r][c];
      penalty += matchesPattern(colBuf) * 40;
    }

    // Rule 4: Dark module balance
    let darkCount = 0;
    for (let r = 0; r < size; r++) {
      for (let c = 0; c < size; c++) {
        if (modules[r][c]) darkCount++;
      }
    }
    const pct = (darkCount * 100) / (size * size);
    const k = Math.floor(Math.abs(pct - 50) / 5);
    penalty += k * 10;

    return penalty;
  }

  function encode(text) {
    const bytes = utf8Bytes(text);
    const spec = pickVersionSpec(bytes.length);
    const dataCodewords = buildDataCodewords(bytes, spec);
    const finalCodewords = interleaveCodewords(dataCodewords, spec);

    const base = createBaseMatrix(spec);
    placeDataBits(base, finalCodewords);

    let bestMask = 0;
    let bestPenalty = Infinity;
    let bestModules = null;

    for (let mask = 0; mask < 8; mask++) {
      const candidate = base.modules.map((row, r) => {
        const copy = new Uint8Array(base.size);
        for (let c = 0; c < base.size; c++) {
          const invert = !base.isFunc[r][c] && maskCondition(mask, r, c);
          copy[c] = invert ? (row[c] ^ 1) : row[c];
        }
        return copy;
      });
      writeFormatBits(candidate, base.size, mask);
      const p = computePenalty(candidate, base.size);
      if (p < bestPenalty) {
        bestPenalty = p;
        bestMask = mask;
        bestModules = candidate;
      }
    }

    return {
      version: spec.ver,
      size: base.size,
      mask: bestMask,
      modules: bestModules
    };
  }

  function toSvg(text, pixelSize, options) {
    const qr = encode(text);
    const opts = options || {};
    const quiet = typeof opts.margin === 'number' ? Math.max(0, Math.floor(opts.margin)) : 4;
    const fg = opts.fg || '#111210';
    const bg = opts.bg || '#FFFFFF';
    const dim = qr.size + quiet * 2;
    const px = Number(pixelSize) > 0 ? Math.round(Number(pixelSize)) : 180;

    // Merge horizontal dark runs into a single compact crisp <path>
    const parts = [];
    for (let r = 0; r < qr.size; r++) {
      const row = qr.modules[r];
      let c = 0;
      while (c < qr.size) {
        if (row[c]) {
          const start = c;
          while (c < qr.size && row[c]) c++;
          const run = c - start;
          parts.push(`M${start + quiet},${r + quiet}h${run}v1h-${run}z`);
        } else {
          c++;
        }
      }
    }

    return (
      `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${dim} ${dim}" width="${px}" height="${px}" shape-rendering="crispEdges" role="img" aria-label="Kod QR">` +
      `<rect width="${dim}" height="${dim}" fill="${bg}"/>` +
      `<path fill="${fg}" d="${parts.join('')}"/>` +
      `</svg>`
    );
  }

  function toDataUrl(text, pixelSize, options) {
    return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(toSvg(text, pixelSize, options));
  }

  const api = {
    encode: encode,
    toSvg: toSvg,
    toDataUrl: toDataUrl
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  }
  if (root) {
    root.ZsaQr = api;
  }
})(typeof window !== 'undefined' ? window : (typeof globalThis !== 'undefined' ? globalThis : this));
