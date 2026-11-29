// Compares two sets from shoot.js, picture by picture and colour by colour, for "prove nothing changed".
// Usage: node compare.js <before> <after> [before again]
// The third folder is a second set of the same build as the first. What differs between those two differs by
// itself, such as a light that drifts, so it is left out of the count.
const { chromium } = require('playwright');
const fs = require('fs');
const [before, after, again] = process.argv.slice(2).map(folder => folder.replace(/\/?$/, '/'));
const url = file => 'data:image/png;base64,' + fs.readFileSync(file).toString('base64');
const read = file => JSON.parse(fs.readFileSync(file));

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage();
  let pictures = 0, colours = 0;
  for (const name of fs.readdirSync(before).filter(file => file.endsWith('.png')).sort()) {
    const pixels = await page.evaluate(async ([a, b, m]) => {
      const data = async source => {
        const image = new Image(); image.src = source; await image.decode();
        const canvas = new OffscreenCanvas(image.width, image.height);
        const context = canvas.getContext('2d'); context.drawImage(image, 0, 0);
        return { width: image.width, height: image.height, data: context.getImageData(0, 0, image.width, image.height).data };
      };
      const A = await data(a), B = await data(b), M = m ? await data(m) : null;
      if (A.width !== B.width || A.height !== B.height) return { size: `${A.width}x${A.height} against ${B.width}x${B.height}` };
      const differs = (x, y, i) => x.data[i] !== y.data[i] || x.data[i + 1] !== y.data[i + 1] || x.data[i + 2] !== y.data[i + 2];
      const same = M && M.width === A.width && M.height === A.height;
      let all = 0, real = 0;
      for (let i = 0; i < A.data.length; i += 4) {
        if (!differs(A, B, i)) continue;
        all++;
        if (!(same && differs(A, M, i))) real++;
      }
      return { all, real };
    }, [url(before + name), url(after + name), again ? url(again + name) : null]);

    const json = name.replace('.png', '.json');
    const a = read(before + json), b = read(after + json), m = again ? read(again + json) : null;
    const lines = [];
    if (a.rows.length !== b.rows.length) lines.push(`elements: ${a.rows.length} became ${b.rows.length}`);
    else a.rows.forEach((row, r) => row.forEach((value, c) => {
      if (c === 0 || value === b.rows[r][c]) return;
      if (m && m.rows.length === a.rows.length && m.rows[r][c] !== value) return;
      lines.push(`${a.colours[c - 1]}: ${value} became ${b.rows[r][c]} at ${row[0].slice(-120)}`);
    }));

    if (pixels.size) { console.log(name, 'SIZE', pixels.size); pictures++; continue; }
    if (pixels.real) pictures++;
    if (lines.length) colours++;
    console.log(name.padEnd(40), 'pixels', pixels.all, again ? `left after the mask ${pixels.real}` : '', 'colours', lines.length);
    lines.slice(0, 10).forEach(line => console.log('    ' + line));
  }
  await browser.close();
  console.log(pictures || colours ? `pixels differ in ${pictures} picture(s), colours in ${colours}` : 'nothing differs');
})();
