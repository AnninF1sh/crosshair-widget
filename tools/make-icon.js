// 生成 app.ico —— 32x32 32bpp BMP 格式的 ICO，手工拼二进制，无第三方依赖
const fs = require('fs');
const path = require('path');

const S = 32;
const px = new Uint8Array(S * S * 4); // RGBA, top-down

function blend(x, y, r, g, b, a) {
  if (x < 0 || y < 0 || x >= S || y >= S) return;
  const i = (y * S + x) * 4;
  const sa = a / 255;
  const da = px[i + 3] / 255;
  const oa = sa + da * (1 - sa);
  if (oa <= 0) { px[i + 3] = 0; return; }
  px[i] = Math.round((r * sa + px[i] * da * (1 - sa)) / oa);
  px[i + 1] = Math.round((g * sa + px[i + 1] * da * (1 - sa)) / oa);
  px[i + 2] = Math.round((b * sa + px[i + 2] * da * (1 - sa)) / oa);
  px[i + 3] = Math.round(oa * 255);
}

function rect(x0, y0, x1, y1, r, g, b, a) {
  for (let y = y0; y <= y1; y++)
    for (let x = x0; x <= x1; x++)
      blend(x, y, r, g, b, a);
}

const cx = 16, cy = 16;
const gap = 3, len = 9;

function arms(w, r, g, b) {
  const half = Math.floor(w / 2);
  const x0 = cx - half, x1 = x0 + w - 1;
  const y0 = cy - half, y1 = y0 + w - 1;
  // 上
  rect(x0, cy - gap - len, x1, cy - gap - 1, r, g, b, 255);
  // 下
  rect(x0, cy + gap, x1, cy + gap + len - 1, r, g, b, 255);
  // 左
  rect(cx - gap - len, y0, cx - gap - 1, y1, r, g, b, 255);
  // 右
  rect(cx + gap, y0, cx + gap + len - 1, y1, r, g, b, 255);
}

// 黑色描边 → 亮青主体 → 中心点
arms(7, 0, 0, 0);
arms(3, 96, 210, 255);
rect(cx - 1, cy - 1, cx, cy, 96, 210, 255, 255);

// 转成 BMP 需要的 bottom-up BGRA
const pixels = Buffer.alloc(S * S * 4);
for (let y = 0; y < S; y++) {
  for (let x = 0; x < S; x++) {
    const s = (y * S + x) * 4;
    const d = ((S - 1 - y) * S + x) * 4;
    pixels[d] = px[s + 2];
    pixels[d + 1] = px[s + 1];
    pixels[d + 2] = px[s];
    pixels[d + 3] = px[s + 3];
  }
}

const bih = Buffer.alloc(40);
bih.writeUInt32LE(40, 0);
bih.writeInt32LE(S, 4);
bih.writeInt32LE(S * 2, 8); // 高度算上 AND mask，所以是两倍
bih.writeUInt16LE(1, 12);
bih.writeUInt16LE(32, 14);
bih.writeUInt32LE(0, 16);
bih.writeUInt32LE(0, 20);
bih.writeInt32LE(0, 24);
bih.writeInt32LE(0, 28);
bih.writeUInt32LE(0, 32);
bih.writeUInt32LE(0, 36);

const andMask = Buffer.alloc(S * 4); // 32x32 单色掩码，全 0（走 alpha 通道）
const image = Buffer.concat([bih, pixels, andMask]);

const header = Buffer.alloc(6);
header.writeUInt16LE(0, 0);
header.writeUInt16LE(1, 2);
header.writeUInt16LE(1, 4);

const entry = Buffer.alloc(16);
entry.writeUInt8(S, 0);
entry.writeUInt8(S, 1);
entry.writeUInt8(0, 2);
entry.writeUInt8(0, 3);
entry.writeUInt16LE(1, 4);
entry.writeUInt16LE(32, 6);
entry.writeUInt32LE(image.length, 8);
entry.writeUInt32LE(22, 12);

const out = path.join(__dirname, '..', 'app.ico');
fs.writeFileSync(out, Buffer.concat([header, entry, image]));
console.log('written: ' + out + '  (' + (22 + image.length) + ' bytes)');
