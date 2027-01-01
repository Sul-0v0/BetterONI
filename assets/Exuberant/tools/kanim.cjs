'use strict';

// One original PNG atlas, one centre-pivot symbol per sprite, one "idle" clip.
// KGlobalAnimParser.ParseBuildData (BILD 10) / ParseAnimData (ANIM 5).
const fs = require('node:fs');
const path = require('node:path');
const units = 200; // KBatchedAnimController defaults to (0.005, -0.005).

function hash(text) {
  let h = 0;
  const lower = text.toLowerCase();
  for (let i = 0; i < lower.length; i++)
    h = (Math.imul(h, 65599) + lower.charCodeAt(i)) | 0;
  return h;
}

class Writer {
  constructor(tag, version) {
    this.chunks = [Buffer.from(tag, 'ascii')];
    this.ints(version);
  }
  ints(...values) {
    const block = Buffer.alloc(values.length * 4);
    values.forEach((v, i) => block.writeInt32LE(v, 4 * i));
    this.chunks.push(block);
  }
  floats(...values) {
    const block = Buffer.alloc(values.length * 4);
    values.forEach((v, i) => {
      if (!Number.isFinite(Math.fround(v))) throw new Error('Invalid float in KAnim');
      block.writeFloatLE(v, 4 * i);
    });
    this.chunks.push(block);
  }
  str(s) {
    const bytes = Buffer.from(s, 'utf8');
    this.ints(bytes.length);
    this.chunks.push(bytes);
  }
  finish(symbols) {
    this.ints(symbols.length);
    for (const s of symbols) {
      this.ints(s.id);
      this.str(s.key);
    }
    return Buffer.concat(this.chunks);
  }
}

function write(dir, name, pngBuffer, atlasW, atlasH, sprites, frames, fps) {
  if (typeof name !== 'string' || !/^[a-zA-Z0-9_-]+$/.test(name) || /_kanim$/i.test(name))
    throw new Error('Use an asset name without a path or _kanim suffix');
  const png = Buffer.from(pngBuffer);
  if (png.length < 24 || png.toString('hex', 0, 8) !== '89504e470d0a1a0a' ||
      png.readUInt32BE(16) !== atlasW || png.readUInt32BE(20) !== atlasH)
    throw new Error('Expected a PNG with the specified atlas dimensions');
  if (!sprites.length || !frames.length || !(fps > 0 && Number.isFinite(fps)))
    throw new Error('A KAnim clip needs sprites, frames and a positive frame rate');

  // Symbol indices are shared within each KAnim batch. Namespace the keys so
  // several FX can use identical sprite labels without sampling each other.
  const used = new Set();
  const symbols = sprites.map(({name: label, x, y, w, h}, i) => {
    if (![x,y,w,h].every(Number.isFinite) || x < 0 || y < 0 || w <= 0 || h <= 0 ||
        x + w > atlasW || y + h > atlasH) throw new Error('Invalid sprite rectangle ' + i);
    const key = name + '_' + i + '_' + label;
    const id = hash(key);
    if (!id || used.has(id)) throw new Error('Duplicate or empty symbol hash ' + key);
    used.add(id);
    return {id,key,x,y,w,h};
  });

  const build = new Writer('BILD', 10);
  build.ints(symbols.length, symbols.length);
  build.str(name);
  for (const {id,x,y,w,h} of symbols) {
    build.ints(id, id, 0, 0, 1); // name, path, channel, flags, frame count
    build.ints(0, 1, 0); // source frame, duration, texture index
    build.floats(0, 0, w, h);
    // The parser changes v to 1-v when loading into Unity.
    build.floats(x / atlasW, y / atlasH, (x+w) / atlasW, (y+h) / atlasH);
  }

  const anim = new Writer('ANIM', 5);
  anim.ints(frames.reduce((sum, frame) => sum + frame.length, 0), frames.length, 1);
  anim.str('idle');
  anim.ints(symbols[0].id);
  anim.floats(fps);
  anim.ints(frames.length);
  let peak = 0;
  for (const [index, frame] of frames.entries()) {
    peak = Math.max(peak, frame.length);
    if (peak > 120) throw new Error('KAnim allows up to 120 visible elements per frame');
    let left = Infinity, top = Infinity, right = -Infinity, bottom = -Infinity;
    const elements = frame.map(({sprite,x,y,w,h,angle=0,alpha=1}) => {
      const s = symbols[sprite];
      if (!Number.isInteger(sprite) || !s || ![x,y,w,h,angle,alpha].every(Number.isFinite) ||
          alpha < 0 || alpha > 1) throw new Error('Invalid element in frame ' + index);
      const a = angle * Math.PI / 180, c = Math.cos(a), d = Math.sin(a);
      const tx = x * units, ty = -y * units;
      const sx = w * units / s.w, sy = h * units / s.h;
      const rx = (Math.abs(c*w) + Math.abs(d*h)) * units / 2;
      const ry = (Math.abs(d*w) + Math.abs(c*h)) * units / 2;
      left = Math.min(left, tx-rx);
      right = Math.max(right, tx+rx);
      top = Math.min(top, ty-ry);
      bottom = Math.max(bottom, ty+ry);
      return {id: s.id, alpha, matrix: [c*sx,d*sx,-d*sy,c*sy,tx,ty]};
    });
    if (elements.length)
      anim.floats((left+right)/2, (top+bottom)/2, right-left, bottom-top);
    else anim.floats(0, 0, 0, 0);
    anim.ints(elements.length);
    for (const {id,alpha,matrix} of elements) {
      anim.ints(id, 0, id, 0);
      anim.floats(alpha, 1, 1, 1, ...matrix, 0);
    }
  }
  anim.ints(peak);
  const folder = path.join(dir, name);
  const base = path.join(folder, name);
  fs.mkdirSync(folder, {recursive: true});
  fs.writeFileSync(base + '.png', png);
  fs.writeFileSync(base + '_build.bytes', build.finish(symbols));
  fs.writeFileSync(base + '_anim.bytes', anim.finish(symbols));
  return folder;
}

module.exports = {write};
