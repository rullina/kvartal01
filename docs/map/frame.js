// Capture 1600x900 map PNGs with Playwright.
//   node docs/map/frame.js <out.png> <cx> <cy> <k>
// Use 220 -90 0.71 for the route or 435 -95 0.30 for the full map. cx and cy set the map center, k sets zoom.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
(async () => {
  const [, , out, cx, cy, k] = process.argv;
  if (!out || cx === undefined) { console.error('usage: node frame.js out.png cx cy k'); process.exit(2); }
  const html = path.resolve(__dirname, 'kvartal01-map.html');
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: 1600, height: 900 }, deviceScaleFactor: 1 });
  const errs = [];
  p.on('pageerror', e => errs.push(e.message));
  await p.goto('file://' + html + '?nointro&poster');
  await p.waitForSelector('body[data-ready="1"]', { timeout: 20000 });
  await p.waitForTimeout(800);
  await p.evaluate(([cx, cy, k]) => { Object.assign(window.__map.cam, { x: +cx, y: +cy, k: +k }); }, [cx, cy, k]);
  await p.waitForTimeout(1200);
  const d = await p.evaluate(() => window.__frame());
  fs.writeFileSync(out, Buffer.from(d.split(',')[1], 'base64'));
  await b.close();
  if (errs.length) { console.error(errs.join('\n')); process.exit(1); }
})();
