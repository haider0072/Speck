// Optional source-art export. Run with @resvg/resvg-js installed when changing the illustrations.
// The Windows compiler consumes the checked-in PNGs. No JavaScript runtime ships with Speck.
const { Resvg } = require('@resvg/resvg-js');
const { readFileSync, writeFileSync } = require('node:fs');
const { join } = require('node:path');
for (const [name, source, width] of [
  ['Scene', 'Scene', 1152], ['TrayScene', 'TrayScene', 1152],
  ['Cheese', 'Cheese', 200], ['Zip', '../../docs/zip', 384], ['Mimo', '../../docs/mimo', 320],
]) {
  const svg = readFileSync(join(__dirname, source + '.svg'));
  const image = new Resvg(svg, { fitTo: { mode: 'width', value: width } }).render();
  writeFileSync(join(__dirname, name + '.png'), image.asPng());
}
