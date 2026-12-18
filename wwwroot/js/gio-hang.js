/*
 * Giỏ hàng ThaiBeer.
 * - Giỏ lưu trong localStorage của trình duyệt: [{ id, soLuong }]. Các trang vẫn được cache dùng chung vì
 *   server không cần biết giỏ của từng khách khi vẽ trang.
 * - Giá, tên, ảnh, phí ship luôn lấy từ API POST /api/gio-hang/tinh-tien (server tính lại từ database).
 * - File nạp 1 lần trong <head>; Turbo Drive đổi trang không chạy lại file này, nên mọi nút đều bắt sự kiện
 *   bằng "event delegation" trên document và mỗi lần vào trang (turbo:load) thì vẽ lại phần cần thiết.
 */
(function () {
    "use strict";

    var KHOA = "thaibeer_gio_hang_v1";
    var SL_TOI_DA = 999;
    var DONG_TOI_DA = 50;

    // ---------- Lưu trữ ----------
    function docGio() {
        try {
            var ds = JSON.parse(localStorage.getItem(KHOA) || "[]");
            if (!Array.isArray(ds)) return [];
            return ds.filter(function (d) { return d && d.id > 0 && d.soLuong > 0; })
                     .map(function (d) { return { id: d.id | 0, soLuong: Math.min(SL_TOI_DA, d.soLuong | 0) }; });
        } catch (e) { return []; }
    }

    function ghiGio(ds) {
        try { localStorage.setItem(KHOA, JSON.stringify(ds.slice(0, DONG_TOI_DA))); } catch (e) { /* hết bộ nhớ / chế độ ẩn danh */ }
        capNhatIcon();
    }

    function themVaoGio(id, soLuong) {
        var ds = docGio();
        var dong = ds.find(function (d) { return d.id === id; });
        if (dong) dong.soLuong = Math.min(SL_TOI_DA, dong.soLuong + soLuong);
        else ds.push({ id: id, soLuong: Math.min(SL_TOI_DA, soLuong) });
        ghiGio(ds);
    }

    function datSoLuong(id, soLuong) {
        var ds = docGio();
        if (soLuong <= 0) ds = ds.filter(function (d) { return d.id !== id; });
        else ds.forEach(function (d) { if (d.id === id) d.soLuong = Math.min(SL_TOI_DA, soLuong); });
        ghiGio(ds);
    }

    function boKhoiGio(ids) {
        if (!ids || !ids.length) return;
        ghiGio(docGio().filter(function (d) { return ids.indexOf(d.id) < 0; }));
    }

    // ---------- Tiện ích ----------
    function tien(n) { return Math.round(n).toLocaleString("vi-VN") + "đ"; }

    function esc(s) {
        return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
            return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
        });
    }

    function soNguyen(v, macDinh) {
        var n = parseInt(v, 10);
        return isNaN(n) ? macDinh : n;
    }

    function chuyenTrang(url) {
        if (window.Turbo && typeof Turbo.visit === "function") Turbo.visit(url);
        else window.location.href = url;
    }

    function capNhatIcon() {
        var tong = docGio().reduce(function (t, d) { return t + d.soLuong; }, 0);
        document.querySelectorAll("[data-so-gio-hang]").forEach(function (el) {
            el.textContent = tong > 99 ? "99+" : String(tong);
            el.classList.toggle("hidden", tong === 0);
        });
    }

    function thongBao(noiDung) {
        var cu = document.getElementById("ghThongBao");
        if (cu) cu.remove();
        var el = document.createElement("div");
        el.id = "ghThongBao";
        el.setAttribute("role", "status");
        el.className = "fixed left-1/2 -translate-x-1/2 bottom-24 z-[60] flex items-center gap-3 bg-[#0B3D1E] text-white text-sm font-semibold rounded-full pl-4 pr-2 py-2 shadow-2xl";
        el.innerHTML = '<i class="fa-solid fa-circle-check text-[#7EE2A0]"></i><span>' + esc(noiDung) + '</span>' +
            '<a href="/gio-hang" class="ml-1 bg-white text-[#0B3D1E] rounded-full px-3 py-1.5 text-xs font-bold hover:bg-[#E6F3EA]">Xem giỏ hàng</a>';
        document.body.appendChild(el);
        setTimeout(function () { if (el.parentNode) el.remove(); }, 3200);
    }

    function goiApiTinhTien(ds) {
        return fetch("/api/gio-hang/tinh-tien", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(ds)
        }).then(function (r) {
            if (!r.ok) throw new Error("HTTP " + r.status);
            return r.json();
        });
    }

    // ---------- Sự kiện chung (một lần cho cả website) ----------
    document.addEventListener("click", function (e) {
        var nut;

        if ((nut = e.target.closest("[data-giam-sl], [data-tang-sl]"))) {
            var khung = nut.closest("[data-o-so-luong]");
            var o = khung && khung.querySelector("input");
            if (o) {
                var sl = soNguyen(o.value, 1) + (nut.hasAttribute("data-tang-sl") ? 1 : -1);
                o.value = Math.max(1, Math.min(SL_TOI_DA, sl));
                o.dispatchEvent(new Event("change", { bubbles: true }));
            }
            return;
        }

        if ((nut = e.target.closest("[data-them-gio], [data-mua-ngay]"))) {
            var muaNgay = nut.hasAttribute("data-mua-ngay");
            var id = soNguyen(nut.getAttribute(muaNgay ? "data-mua-ngay" : "data-them-gio"), 0);
            if (id <= 0) return;
            var oSoLuong = document.querySelector('[data-so-luong-cho="' + id + '"]');
            var soLuong = Math.max(1, Math.min(SL_TOI_DA, soNguyen(oSoLuong && oSoLuong.value, 1)));
            themVaoGio(id, soLuong);
            if (muaNgay) chuyenTrang("/gio-hang");
            else thongBao("Đã thêm " + soLuong + " vào giỏ hàng");
            return;
        }

        if ((nut = e.target.closest("[data-gh-xoa]"))) {
            datSoLuong(soNguyen(nut.getAttribute("data-gh-xoa"), 0), 0);
            veTrangGioHang();
        }
    });

    // Ô số lượng: chỉ cho số 1..999; trong trang giỏ hàng thì cập nhật giỏ và tính lại tiền
    document.addEventListener("change", function (e) {
        var o = e.target;
        if (!o.matches || !o.matches("[data-so-luong-cho], [data-gh-sl]")) return;
        var sl = Math.max(1, Math.min(SL_TOI_DA, soNguyen(o.value, 1)));
        o.value = sl;
        if (o.hasAttribute("data-gh-sl")) {
            datSoLuong(soNguyen(o.getAttribute("data-gh-sl"), 0), sl);
            veTrangGioHangTre();
        }
    });

    // Đồng bộ khi mở website ở nhiều tab
    window.addEventListener("storage", function (e) {
        if (e.key !== KHOA) return;
        capNhatIcon();
        if (document.getElementById("gioHangApp")) veTrangGioHang();
    });

    // ---------- Trang giỏ hàng /gio-hang ----------
    var henGio = null;
    function veTrangGioHangTre() {
        clearTimeout(henGio);
        henGio = setTimeout(veTrangGioHang, 300);
    }

    // Kết quả tính tiền gần nhất (theo đúng nội dung giỏ) lưu trong sessionStorage: mở lại trang giỏ hàng là hiện ngay,
    // không phải chờ API; ngay sau đó vẫn gọi API để cập nhật giá mới nhất.
    var KHOA_KQ = "thaibeer_gio_hang_kq";
    function docKetQuaDaLuu(ds) {
        try {
            var luu = JSON.parse(sessionStorage.getItem(KHOA_KQ) || "null");
            return luu && luu.gio === JSON.stringify(ds) ? luu.kq : null;
        } catch (e) { return null; }
    }
    function luuKetQua(ds, kq) {
        try { sessionStorage.setItem(KHOA_KQ, JSON.stringify({ gio: JSON.stringify(ds), kq: kq })); } catch (e) { }
    }

    function veKetQuaGioHang(app, kq) {
        app.querySelector("[data-gh-danh-sach]").innerHTML = kq.dong.map(veDong).join("");
        app.querySelector("[data-gh-tom-tat]").innerHTML = veTomTat(kq, true);
        app.querySelector("[data-gh-ship]").innerHTML = veThanhShip(kq);
        hienTrang(app, "co-hang");
    }

    var lanVe = 0;
    function veTrangGioHang() {
        var app = document.getElementById("gioHangApp");
        if (!app) return;
        var ds = docGio();
        var ma = ++lanVe;

        if (!ds.length) { hienTrang(app, "trong"); return; }

        var daLuu = docKetQuaDaLuu(ds);
        if (daLuu && daLuu.dong && daLuu.dong.length) veKetQuaGioHang(app, daLuu);

        app.setAttribute("aria-busy", "true");
        goiApiTinhTien(ds).then(function (kq) {
            if (ma !== lanVe) return; // đã có lần vẽ mới hơn
            boKhoiGio(kq.khongConBan);
            if (!kq.dong.length) { hienTrang(app, "trong"); return; }
            luuKetQua(docGio(), kq);
            // Ô số lượng đang được gõ thì không vẽ lại (tránh mất con trỏ); lần đổi kế tiếp sẽ vẽ
            if (document.activeElement && document.activeElement.hasAttribute("data-gh-sl")) return;
            veKetQuaGioHang(app, kq);
        }).catch(function () {
            if (ma === lanVe && !daLuu) hienTrang(app, "loi");
        }).finally(function () { app.removeAttribute("aria-busy"); });
    }

    function hienTrang(app, trangThai) {
        app.querySelectorAll("[data-gh-trang-thai]").forEach(function (el) {
            el.classList.toggle("hidden", el.getAttribute("data-gh-trang-thai") !== trangThai);
        });
    }

    function veDong(d) {
        var gia = d.choBaoGia
            ? '<span class="text-[#8A5A00]">Liên hệ</span>'
            : tien(d.donGia);
        var ghiChu = d.choBaoGia
            ? '<span class="text-[11px] font-semibold text-[#8A5A00] bg-[#FFF4DA] rounded-full px-2 py-0.5">Chờ shop báo giá</span>'
            : '<span class="text-xs text-[#5F6F66]">Thành tiền: <b class="text-[#1F2A24]">' + tien(d.thanhTien) + '</b></span>';
        return '' +
            '<div class="bg-white border border-[#E1ECE5] rounded-2xl p-3 sm:p-4 flex gap-3 sm:gap-4">' +
                '<a href="/san-pham/' + encodeURIComponent(d.slug) + '" class="w-20 h-24 sm:w-24 sm:h-28 shrink-0 rounded-xl bg-[#F2F8F4] flex items-center justify-center overflow-hidden">' +
                    '<img src="' + esc(d.anhNho || "/images/no-image.svg") + '" alt="" loading="lazy" class="max-h-full max-w-full object-contain p-1.5" onerror="this.onerror=null;this.src=\'/images/no-image.svg\'">' +
                '</a>' +
                '<div class="flex-1 min-w-0 flex flex-col gap-1">' +
                    '<div class="flex items-start justify-between gap-2">' +
                        '<a href="/san-pham/' + encodeURIComponent(d.slug) + '" class="text-sm sm:text-base font-bold text-[#0B3D1E] leading-snug hover:text-[#007A29]">' + esc(d.ten) + '</a>' +
                        '<button type="button" data-gh-xoa="' + d.id + '" class="shrink-0 w-9 h-9 -mt-1 -mr-1 rounded-full text-[#9AA8A0] hover:text-[#B4231A] hover:bg-[#FDECEA] flex items-center justify-center transition" aria-label="Xóa ' + esc(d.ten) + ' khỏi giỏ"><i class="fa-solid fa-trash-can text-sm"></i></button>' +
                    '</div>' +
                    '<div class="text-xs text-[#5F6F66]">' + esc(d.quyCach || "") + '</div>' +
                    '<div class="mt-auto pt-2 flex flex-wrap items-center justify-between gap-2">' +
                        '<div class="text-base font-extrabold text-[#007A29]">' + gia + '</div>' +
                        '<div class="flex items-center border border-[#CFE0D5] rounded-full h-10 bg-white" data-o-so-luong>' +
                            '<button type="button" data-giam-sl class="w-10 h-10 text-lg text-[#0B5D2A] hover:bg-[#EEF8F1] rounded-l-full" aria-label="Giảm số lượng">−</button>' +
                            '<input type="number" min="1" max="999" inputmode="numeric" value="' + d.soLuong + '" data-gh-sl="' + d.id + '" aria-label="Số lượng ' + esc(d.ten) + '" class="o-so-luong w-11 h-9 text-center font-bold bg-transparent border-0 focus:outline-none">' +
                            '<button type="button" data-tang-sl class="w-10 h-10 text-lg text-[#0B5D2A] hover:bg-[#EEF8F1] rounded-r-full" aria-label="Tăng số lượng">+</button>' +
                        '</div>' +
                    '</div>' +
                    '<div>' + ghiChu + '</div>' +
                '</div>' +
            '</div>';
    }

    /** Thông báo phí ship + thanh tiến độ tới mức miễn phí. */
    function veThanhShip(kq) {
        if (kq.coSanPhamChoBaoGia) {
            return '<div class="flex items-start gap-2.5 text-sm text-[#8A5A00]"><i class="fa-solid fa-circle-info mt-0.5"></i>' +
                '<span>Giỏ có sản phẩm chưa có giá. Bạn cứ gửi đơn, shop sẽ gọi báo giá và phí ship trước khi giao.</span></div>';
        }
        var tamTinh = kq.tamTinh;
        var dong;
        if (kq.nguongTiepTheo != null) {
            var thieu = kq.nguongTiepTheo - tamTinh;
            dong = kq.phiShipTiepTheo === 0
                ? 'Mua thêm <b>' + tien(thieu) + '</b> để được <b>miễn phí ship</b>'
                : 'Mua thêm <b>' + tien(thieu) + '</b> để phí ship chỉ còn <b>' + tien(kq.phiShipTiepTheo) + '</b>';
        } else if (kq.phiShip === 0) {
            dong = '<i class="fa-solid fa-truck-fast mr-1"></i> Tuyệt! Đơn của bạn được <b>miễn phí giao hàng</b>';
        } else {
            dong = '<i class="fa-solid fa-truck-fast mr-1"></i> Giao hàng tận nơi, thanh toán khi nhận';
        }
        var thanh = "";
        if (kq.nguongMienPhi) {
            var phanTram = Math.min(100, Math.round(tamTinh / kq.nguongMienPhi * 100));
            thanh = '<div class="mt-2.5 h-2 rounded-full bg-[#E3EFE7] overflow-hidden"><div class="h-2 rounded-full bg-[#007A29] transition-all duration-500" style="width:' + phanTram + '%"></div></div>';
        }
        return '<div class="text-sm text-[#165C31]">' + dong + '</div>' + thanh;
    }

    /** Khối Tạm tính / Phí ship / Tổng cộng (dùng cho cả trang giỏ hàng và trang đặt hàng). */
    function veTomTat(kq, coNutDatHang) {
        var phiShip, tong, nut;
        if (kq.coSanPhamChoBaoGia) {
            phiShip = '<span class="text-[#8A5A00]">Shop báo sau</span>';
            tong = '<span class="text-[#8A5A00]">Chờ báo giá</span>';
        } else if (kq.phiShip == null) {
            phiShip = '<span class="text-[#8A5A00]">Shop báo sau</span>';
            tong = tien(kq.tamTinh) + '<span class="text-xs font-semibold text-[#5F6F66]"> + ship</span>';
        } else {
            phiShip = kq.phiShip === 0 ? '<span class="text-[#007A29]">Miễn phí</span>' : tien(kq.phiShip);
            tong = tien(kq.tongTien);
        }
        var tamTinh = tien(kq.tamTinh) + (kq.coSanPhamChoBaoGia ? '<span class="text-xs text-[#8A5A00]"> + chờ báo giá</span>' : "");
        nut = coNutDatHang
            ? '<a href="/dat-hang" class="mt-4 h-12 rounded-full bg-[#007A29] hover:bg-[#006020] text-white font-bold text-sm shadow-md transition flex items-center justify-center gap-2">' +
              (kq.coSanPhamChoBaoGia ? 'Gửi đơn để nhận báo giá' : 'Tiến hành đặt hàng') + ' <i class="fa-solid fa-arrow-right text-xs"></i></a>'
            : "";
        return '' +
            '<div class="space-y-2.5 text-sm">' +
                '<div class="flex justify-between gap-3 text-[#4B5A52]"><span>Tạm tính (' + kq.tongSoLuong + ' sản phẩm)</span><span class="font-semibold text-[#1F2A24] text-right">' + tamTinh + '</span></div>' +
                '<div class="flex justify-between gap-3 text-[#4B5A52]"><span>Phí giao hàng</span><span class="font-semibold text-right">' + phiShip + '</span></div>' +
                '<div class="flex justify-between items-baseline gap-3 pt-3 border-t border-dashed border-[#DCE8E0]"><span class="font-bold text-[#1F2A24]">Tổng cộng</span><span class="text-xl font-extrabold text-[#007A29] text-right">' + tong + '</span></div>' +
            '</div>' + nut;
    }

    // ---------- Trang đặt hàng /dat-hang ----------
    function veTrangDatHang() {
        var app = document.getElementById("datHangApp");
        if (!app) return;
        var oJson = document.getElementById("GioHangJson");
        var nutGui = app.querySelector("[data-dh-gui]");
        var ds = docGio();
        if (oJson) oJson.value = JSON.stringify(ds);

        if (!ds.length) {
            hienTrang(app, "trong");
            if (nutGui) nutGui.disabled = true;
            return;
        }

        goiApiTinhTien(ds).then(function (kq) {
            boKhoiGio(kq.khongConBan);
            if (oJson) oJson.value = JSON.stringify(docGio());
            if (!kq.dong.length) { hienTrang(app, "trong"); if (nutGui) nutGui.disabled = true; return; }

            app.querySelector("[data-dh-danh-sach]").innerHTML = kq.dong.map(function (d) {
                return '<div class="flex items-center gap-3 py-2.5">' +
                    '<div class="w-12 h-14 shrink-0 rounded-lg bg-[#F2F8F4] flex items-center justify-center overflow-hidden"><img src="' + esc(d.anhNho || "/images/no-image.svg") + '" alt="" class="max-h-full max-w-full object-contain p-1" onerror="this.onerror=null;this.src=\'/images/no-image.svg\'"></div>' +
                    '<div class="flex-1 min-w-0"><div class="text-sm font-semibold text-[#1F2A24] leading-snug">' + esc(d.ten) + '</div>' +
                    '<div class="text-xs text-[#5F6F66]">' + d.soLuong + ' × ' + (d.choBaoGia ? 'Liên hệ' : tien(d.donGia)) + '</div></div>' +
                    '<div class="text-sm font-bold ' + (d.choBaoGia ? 'text-[#8A5A00]' : 'text-[#1F2A24]') + '">' + (d.choBaoGia ? 'Báo giá' : tien(d.thanhTien)) + '</div>' +
                '</div>';
            }).join("");
            app.querySelector("[data-dh-tom-tat]").innerHTML = veTomTat(kq, false);
            if (nutGui) {
                nutGui.disabled = false;
                var nhan = nutGui.querySelector("[data-dh-nhan]");
                if (nhan) nhan.textContent = kq.coSanPhamChoBaoGia ? "Gửi đơn để nhận báo giá" : "Đặt hàng · Thanh toán khi nhận";
            }
            hienTrang(app, "co-hang");
        }).catch(function () {
            hienTrang(app, "loi");
        });
    }

    // Gửi form đặt hàng: lấy giỏ mới nhất và chống bấm 2 lần
    document.addEventListener("submit", function (e) {
        var form = e.target;
        if (!form.matches || !form.matches("[data-dh-form]")) return;
        var oJson = document.getElementById("GioHangJson");
        if (oJson) oJson.value = JSON.stringify(docGio());
        var nut = form.querySelector("[data-dh-gui]");
        if (nut) {
            if (nut.dataset.dangGui === "1") { e.preventDefault(); return; }
            nut.dataset.dangGui = "1";
            setTimeout(function () { nut.dataset.dangGui = ""; }, 8000);
        }
    });

    // ---------- Khởi tạo mỗi lần vào trang ----------
    function khoiTao() {
        // Trang "Đặt hàng thành công": xóa giỏ
        if (document.querySelector("[data-xoa-gio-hang]")) {
            try { localStorage.removeItem(KHOA); sessionStorage.removeItem(KHOA_KQ); } catch (e) { }
        }
        capNhatIcon();
        veTrangGioHang();
        veTrangDatHang();
    }

    document.addEventListener("turbo:load", khoiTao);
    if (document.readyState !== "loading") khoiTao();
    else document.addEventListener("DOMContentLoaded", khoiTao);

    window.GioHangThaiBeer = { doc: docGio, them: themVaoGio, datSoLuong: datSoLuong, capNhatIcon: capNhatIcon };
})();
