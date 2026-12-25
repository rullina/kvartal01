// Bake transparent thumbnails for offline machines without WebGL, from the same meshes.
const { chromium } = require('playwright');
const fs = require('node:fs');
const path = require('node:path');
(async () => {
  const browser = await chromium.launch({
    executablePath: process.env.CHROME_BIN,
    args: ['--enable-unsafe-swiftshader'],
  });
  try {
    const page = await browser.newPage({ offline: true });
    await page.addScriptTag({ path: path.join(__dirname, 'scene.js') });
    const images = await page.evaluate(async (models) => {
      const canvas = document.createElement('canvas'),
        draw = createSurface(canvas);
      const result = {};
      for (const key of ['district', 'lot', 'steering', 'physics', 'audio']) {
        const [yaw, pitch, packed] = models[key];
        const mesh = { yaw: (yaw * Math.PI) / 180, pitch: (pitch * Math.PI) / 180, packed };
        await decodeMesh(mesh);
        draw([{ mesh, x: 320, y: 320, size: 480, turn: 0, tilt: 0 }], 640, 640);
        result[key] = canvas.toDataURL('image/webp', 0.95);
      }
      return result;
    }, require('./models.json'));
    fs.writeFileSync(path.join(__dirname, 'stills.json'), JSON.stringify(images) + '\n');
  } finally {
    await browser.close();
  }
})().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
