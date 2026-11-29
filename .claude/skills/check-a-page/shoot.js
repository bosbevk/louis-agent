// Photographs a running site for "prove nothing changed" (check-a-page): every page in every theme, light and dark,
// at 1920 by 1080 with motion reduced, as a full-page picture and a list of every element's computed colours.
// Usage: BASE=http://127.0.0.1:5083 PAGES=/,/contact THEMES=glass,flat node shoot.js <folder for this set>
// BOOTSTRAP_DIST, when set, is an unpacked bootstrap dist folder handed to the page where its host is refused.
const { chromium } = require('playwright');
const fs = require('fs');
const out = process.argv[2].replace(/\/?$/, '/');
const base = process.env.BASE || 'http://127.0.0.1:5083';
const pages = (process.env.PAGES || '/').split(',');
const themes = (process.env.THEMES || 'glass,flat').split(',');
const dist = process.env.BOOTSTRAP_DIST;
const colours = ['color', 'background-color', 'border-top-color', 'border-right-color', 'border-bottom-color',
  'border-left-color', 'outline-color', 'text-decoration-color', 'fill', 'stroke', 'box-shadow', 'background-image',
  'text-shadow', 'opacity'];
fs.mkdirSync(out, { recursive: true });

(async () => {
  const proxy = process.env.HTTPS_PROXY ? { server: process.env.HTTPS_PROXY, bypass: '127.0.0.1,localhost' } : undefined;
  const browser = await chromium.launch({ proxy });
  for (const theme of themes) for (const style of ['light', 'dark']) {
    const context = await browser.newContext({ viewport: { width: 1920, height: 1080 }, reducedMotion: 'reduce' });
    await context.addInitScript(([t, s]) => { localStorage.setItem('site.theme', t); localStorage.setItem('site.style', s); }, [theme, style]);
    const page = await context.newPage();
    if (dist) await page.route('**/cdn.jsdelivr.net/**', r => r.fulfill(r.request().url().includes('.css')
      ? { path: dist + 'css/bootstrap.min.css', contentType: 'text/css' }
      : { path: dist + 'js/bootstrap.bundle.min.js', contentType: 'application/javascript' }));
    for (const path of pages) {
      await page.goto(base + path, { waitUntil: 'networkidle' });
      await page.waitForSelector('.loading', { state: 'detached' }).catch(() => {});
      // Scroll down and back once, so what draws itself as it comes into view has drawn.
      await page.evaluate(async () => {
        for (let y = 0; y < document.body.scrollHeight; y += 700) { window.scrollTo(0, y); await new Promise(r => setTimeout(r, 100)); }
        window.scrollTo(0, 0);
      });
      await page.waitForTimeout(1500);
      const name = `${path === '/' ? 'home' : path.replace(/^\//, '').replace(/\//g, '-')}-${theme}-${style}`;
      await page.screenshot({ path: out + name + '.png', fullPage: true });
      const rows = await page.evaluate(props => [...document.querySelectorAll('body *')].map(element => {
        const style = getComputedStyle(element);
        const where = [];
        for (let e = element; e && e !== document.body; e = e.parentElement) where.unshift(e.tagName.toLowerCase() + [...e.classList].map(c => '.' + c).join(''));
        return [where.join(' > '), ...props.map(p => style.getPropertyValue(p).trim())];
      }), colours);
      fs.writeFileSync(out + name + '.json', JSON.stringify({ colours, rows }));
      console.log(name, rows.length, 'elements');
    }
    await context.close();
  }
  await browser.close();
})();
