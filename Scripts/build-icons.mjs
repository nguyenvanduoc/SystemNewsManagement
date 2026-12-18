/**
 * Tạo bộ icon Font Awesome RÚT GỌN cho trang khách: chỉ giữ các icon thực sự dùng trong Views/ và wwwroot/js/.
 * Font icon đầy đủ ~270 KB (solid + brands) → còn vài chục KB, tự host nên không chặn hiển thị bởi cdnjs.
 *
 * ⚠️ Mỗi khi dùng icon Font Awesome MỚI ở trang khách (Views/**, wwwroot/js/**) phải chạy lại:
 *     Windows:  powershell -ExecutionPolicy Bypass -File Scripts\build-icons.ps1
 * Kết quả: wwwroot/lib/fontawesome/fa-subset.min.css + webfonts/*.woff2
 * (Trang Quản trị vẫn dùng Font Awesome đầy đủ từ CDN, không bị ảnh hưởng.)
 *
 * Chạy trực tiếp: node Scripts/build-icons.mjs <thư mục chứa node_modules có subset-font và @fortawesome/fontawesome-free>
 */
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const goc = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
const thuMucModule = path.resolve(process.argv[2] || path.join(goc, 'Scripts', '.icon-build'));
const require = createRequire(path.join(thuMucModule, 'node_modules', 'noop.js'));
const subsetFont = require('subset-font');
const faGoc = path.join(thuMucModule, 'node_modules', '@fortawesome', 'fontawesome-free');

// 1. Tìm tên icon đang dùng
const QUET = ['Views', path.join('wwwroot', 'js')];
const BO_QUA = new Set(['fa-solid', 'fa-regular', 'fa-brands', 'fa-spin', 'fa-pulse', 'fa-fw', 'fa-lg', 'fa-xl', 'fa-2x', 'fa-3x', 'fa-sm', 'fa-xs']);
const daDung = new Set();
function quet(thuMuc) {
  for (const ten of fs.readdirSync(thuMuc, { withFileTypes: true })) {
    const p = path.join(thuMuc, ten.name);
    if (ten.isDirectory()) { quet(p); continue; }
    if (!/\.(cshtml|js)$/.test(ten.name) || p.includes(path.join('wwwroot', 'lib'))) continue;
    for (const m of fs.readFileSync(p, 'utf8').matchAll(/\bfa-[a-z0-9-]+/g)) if (!BO_QUA.has(m[0])) daDung.add(m[0]);
  }
}
QUET.forEach((t) => quet(path.join(goc, t)));

// 2. Lọc CSS: giữ phần khung (.fa, animation, @font-face...) + đúng các quy tắc icon đang dùng
const css = fs.readFileSync(path.join(faGoc, 'css', 'all.min.css'), 'utf8');
const ketQua = [];
const maIcon = new Set();
const reQuyTac = /([^{}]+)\{([^{}]*)\}/g;
let m;
// @keyframes có ngoặc lồng nhau: tách riêng trước
const keyframes = css.match(/@keyframes [a-z-]+\{(?:[^{}]*\{[^{}]*\})*[^{}]*\}/g) || [];
const cssKhongKeyframes = css.replace(/@keyframes [a-z-]+\{(?:[^{}]*\{[^{}]*\})*[^{}]*\}/g, '');
const reMedia = /@media[^{]+\{((?:[^{}]*\{[^{}]*\})*)[^{}]*\}/g;
const media = cssKhongKeyframes.match(reMedia) || [];
const cssPhang = cssKhongKeyframes.replace(reMedia, '');
while ((m = reQuyTac.exec(cssPhang))) {
  const chon = m[1].trim(), than = m[2];
  if (chon.startsWith('@font-face')) {
    if (than.includes('v4compatibility')) continue;
    ketQua.push('@font-face{' + than
      .replace(/src:[^;}]+/, (s) => 'src:' + s.match(/url\([^)]*\.woff2\) format\("woff2"\)/)[0].replace('../webfonts/', 'webfonts/')) + '}');
    continue;
  }
  const cacChon = chon.split(',').map((s) => s.trim());
  const laIcon = cacChon.every((s) => /^\.fa-[a-z0-9-]+:before$/.test(s));
  if (!laIcon) { ketQua.push(chon + '{' + than + '}'); continue; }
  const giu = cacChon.filter((s) => daDung.has(s.slice(1, -':before'.length)));
  if (giu.length === 0) continue;
  ketQua.push(giu.join(',') + '{' + than + '}');
  const mc = than.match(/content:"\\([0-9a-f]+)"/);
  if (mc) maIcon.add(parseInt(mc[1], 16));
}
const cssMoi = '/* Font Awesome Free 6.5.2 (fontawesome.com, CC BY 4.0 / SIL OFL 1.1) - bản rút gọn tự sinh bởi Scripts/build-icons.mjs, KHÔNG sửa tay */\n'
  + ketQua.join('') + media.join('') + keyframes.join('');

// 3. Cắt font: mỗi font chỉ giữ các mã icon đang dùng
const dich = path.join(goc, 'wwwroot', 'lib', 'fontawesome');
fs.mkdirSync(path.join(dich, 'webfonts'), { recursive: true });
const chuoi = String.fromCodePoint(...maIcon);
let tongTruoc = 0, tongSau = 0;
for (const f of ['fa-solid-900', 'fa-regular-400', 'fa-brands-400']) {
  const goc2 = fs.readFileSync(path.join(faGoc, 'webfonts', f + '.woff2'));
  const moi = await subsetFont(goc2, chuoi, { targetFormat: 'woff2' });
  fs.writeFileSync(path.join(dich, 'webfonts', f + '.woff2'), moi);
  tongTruoc += goc2.length; tongSau += moi.length;
}
fs.writeFileSync(path.join(dich, 'fa-subset.min.css'), cssMoi);

const thieu = [...daDung].filter((t) => !new RegExp('\\.' + t + ':before').test(cssMoi));
console.log(`Icon đang dùng: ${daDung.size} | CSS: ${(css.length / 1024).toFixed(0)} KB → ${(cssMoi.length / 1024).toFixed(0)} KB | Font: ${(tongTruoc / 1024).toFixed(0)} KB → ${(tongSau / 1024).toFixed(0)} KB`);
if (thieu.length) console.log('Không phải tên icon (bỏ qua): ' + thieu.join(', '));
