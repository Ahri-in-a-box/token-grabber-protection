// Génère les icônes PNG de l'extension sans dépendance externe.
// Dessine un bouclier avec une coche, encode en PNG RGBA (zlib via node:zlib).
import { deflateSync } from 'node:zlib';
import { writeFileSync, mkdirSync } from 'node:fs';
import path from 'node:path';

const outDir = path.join(
  path.dirname(new URL(import.meta.url).pathname),
  '..',
  'extension',
  'public',
  'icons',
);
mkdirSync(outDir, { recursive: true });

// --- Encodeur PNG minimal ---------------------------------------------------
const CRC_TABLE = (() => {
  const t = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    t[n] = c >>> 0;
  }
  return t;
})();

function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function chunk(type, data) {
  const typeBuf = Buffer.from(type, 'ascii');
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length, 0);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(Buffer.concat([typeBuf, data])), 0);
  return Buffer.concat([len, typeBuf, data, crc]);
}

function encodePng(width, height, rgba) {
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // color type RGBA
  // compression/filter/interlace = 0

  // scanlines avec octet de filtre (0) en tête
  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    raw[y * (stride + 1)] = 0;
    rgba.copy(raw, y * (stride + 1) + 1, y * stride, y * stride + stride);
  }
  const idat = deflateSync(raw, { level: 9 });
  return Buffer.concat([
    sig,
    chunk('IHDR', ihdr),
    chunk('IDAT', idat),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

// --- Dessin du bouclier -----------------------------------------------------
function shieldAlpha(nx, ny) {
  // nx, ny ∈ [-1, 1]. Renvoie 1 à l'intérieur du bouclier, sinon 0.
  if (ny < -0.82 || ny > 0.92) return 0;
  let halfWidth;
  if (ny < 0.05) {
    halfWidth = 0.72; // partie haute droite
  } else {
    // taper vers la pointe du bas
    const t = (ny - 0.05) / (0.92 - 0.05);
    halfWidth = 0.72 * (1 - t * t);
  }
  return Math.abs(nx) <= halfWidth ? 1 : 0;
}

function checkAlpha(nx, ny) {
  // Coche épaisse centrée.
  const thick = 0.14;
  // segment montant long : de (-0.05, 0.35) à (0.4, -0.3)
  const inSeg = (ax, ay, bx, by, px, py, w) => {
    const dx = bx - ax, dy = by - ay;
    const len2 = dx * dx + dy * dy;
    let t = ((px - ax) * dx + (py - ay) * dy) / len2;
    t = Math.max(0, Math.min(1, t));
    const cx = ax + t * dx, cy = ay + t * dy;
    const d = Math.hypot(px - cx, py - cy);
    return d <= w ? 1 : 0;
  };
  return Math.max(
    inSeg(-0.3, 0.0, -0.05, 0.3, nx, ny, thick),
    inSeg(-0.05, 0.3, 0.42, -0.35, nx, ny, thick),
  );
}

function renderIcon(size) {
  const rgba = Buffer.alloc(size * size * 4);
  const fill = [37, 99, 235]; // bleu #2563EB
  const check = [255, 255, 255];
  const ss = 3; // supersampling
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      let shieldCov = 0, checkCov = 0;
      for (let sy = 0; sy < ss; sy++) {
        for (let sx = 0; sx < ss; sx++) {
          const px = (x + (sx + 0.5) / ss) / size;
          const py = (y + (sy + 0.5) / ss) / size;
          const nx = (px - 0.5) * 2;
          const ny = (py - 0.5) * 2;
          shieldCov += shieldAlpha(nx, ny);
          checkCov += checkAlpha(nx, ny);
        }
      }
      const n = ss * ss;
      shieldCov /= n;
      checkCov /= n;
      const idx = (y * size + x) * 4;
      if (shieldCov === 0) {
        rgba[idx + 3] = 0;
        continue;
      }
      // mélange coche (blanc) par-dessus le bouclier
      const r = fill[0] * (1 - checkCov) + check[0] * checkCov;
      const g = fill[1] * (1 - checkCov) + check[1] * checkCov;
      const b = fill[2] * (1 - checkCov) + check[2] * checkCov;
      rgba[idx] = Math.round(r);
      rgba[idx + 1] = Math.round(g);
      rgba[idx + 2] = Math.round(b);
      rgba[idx + 3] = Math.round(shieldCov * 255);
    }
  }
  return encodePng(size, size, rgba);
}

for (const size of [16, 32, 48, 128]) {
  const png = renderIcon(size);
  writeFileSync(path.join(outDir, `icon-${size}.png`), png);
  console.log(`icon-${size}.png (${png.length} octets)`);
}
