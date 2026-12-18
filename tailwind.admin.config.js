/**
 * Cấu hình Tailwind CSS cho TRANG QUẢN TRỊ (Areas/QuanTri + trang đăng nhập /adminthaibeer).
 * Thay cho Tailwind Play CDN (cdn.tailwindcss.com) - CDN dựng CSS trong trình duyệt mỗi lần mở trang, rất chậm.
 *
 * ⚠️ Mỗi khi THÊM class Tailwind MỚI vào trang Quản trị phải dựng lại CSS:
 *     Windows:  powershell -ExecutionPolicy Bypass -File Scripts\build-css.ps1
 * Class trong file .cs (vd MauDonHang trả về chuỗi class) và wwwroot/js/bao-don-moi.js cũng được quét.
 */
module.exports = {
  content: [
    './Areas/**/*.cshtml',
    './Areas/**/*.cs',
    './Views/AdminThaiBeer/**/*.cshtml',
    './wwwroot/js/bao-don-moi.js',
  ],
  theme: {
    extend: {
      colors: {
        thaigold: '#D4AF37',
        thaiamber: '#F59E0B',
        thaidark: '#121214',
        thaihover: '#22201E',
      },
    },
  },
};
