/*
 * Báo đơn hàng mới cho shop trên mọi trang Quản trị.
 * - Khoảng 20 giây hỏi GET /quan-tri/don-hang/kiem-tra-don-moi?sauId=<id đơn lớn nhất đã biết>.
 * - Có đơn mới: kêu chuông, hiện popup góc phải (bấm để mở đơn), cập nhật số đỏ trên menu, thêm "(n)" vào tiêu đề tab,
 *   và hiện thông báo của hệ điều hành nếu đã bấm "Bật báo đơn mới".
 * - Id đơn lớn nhất đã báo được lưu trong localStorage, nên chuyển trang hay mở nhiều tab cũng không báo trùng.
 * Lưu ý: chỉ báo khi có ít nhất một tab Quản trị đang mở (máy tính hoặc điện thoại).
 */
(function () {
    "use strict";

    var KHOA_ID = "thaibeer_qt_don_lon_nhat";
    var CHU_KY_MS = 20000;
    var tieuDeGoc = document.title;
    var soChuaXem = 0;

    // null = trình duyệt này chưa từng mở trang Quản trị (khác với 0 = lúc đó chưa có đơn nào)
    function docId() {
        var v = null;
        try { v = localStorage.getItem(KHOA_ID); } catch (e) { }
        return v === null ? null : (parseInt(v, 10) || 0);
    }
    function ghiId(id) { try { localStorage.setItem(KHOA_ID, String(id)); } catch (e) { } }

    function esc(s) {
        return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) {
            return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c];
        });
    }

    // ---------- Chuông "ting-tong" bằng Web Audio (không cần file âm thanh) ----------
    var amThanh = null;
    function keuChuong() {
        try {
            amThanh = amThanh || new (window.AudioContext || window.webkitAudioContext)();
            if (amThanh.state === "suspended") amThanh.resume();
            [[880, 0], [660, 0.22]].forEach(function (n) {
                var o = amThanh.createOscillator(), g = amThanh.createGain();
                o.type = "sine"; o.frequency.value = n[0];
                g.gain.setValueAtTime(0.0001, amThanh.currentTime + n[1]);
                g.gain.exponentialRampToValueAtTime(0.25, amThanh.currentTime + n[1] + 0.02);
                g.gain.exponentialRampToValueAtTime(0.0001, amThanh.currentTime + n[1] + 0.5);
                o.connect(g); g.connect(amThanh.destination);
                o.start(amThanh.currentTime + n[1]); o.stop(amThanh.currentTime + n[1] + 0.55);
            });
        } catch (e) { /* trình duyệt chặn âm thanh khi chưa có thao tác nào trên trang */ }
        if (navigator.vibrate) navigator.vibrate([200, 100, 200]);
    }
    // Trình duyệt chỉ cho phát âm thanh sau khi người dùng bấm vào trang: mở sẵn bộ âm thanh ở lần bấm đầu tiên
    document.addEventListener("click", function moAmThanh() {
        try { amThanh = amThanh || new (window.AudioContext || window.webkitAudioContext)(); amThanh.resume(); } catch (e) { }
        document.removeEventListener("click", moAmThanh);
    });

    // ---------- Hiển thị ----------
    function capNhatSoDo(so) {
        document.querySelectorAll("[data-so-don-can-xu-ly]").forEach(function (el) {
            el.textContent = so;
            el.classList.toggle("hidden", !(so > 0));
        });
    }

    function capNhatTieuDe() {
        document.title = soChuaXem > 0 ? "(" + soChuaXem + ") Đơn mới · " + tieuDeGoc : tieuDeGoc;
    }

    function hienPopup(don) {
        var khung = document.getElementById("khungDonMoi");
        if (!khung) return;
        var el = document.createElement("a");
        el.href = "/quan-tri/don-hang/" + don.id;
        el.setAttribute("data-popup-don", don.maDon);
        el.className = "block bg-stone-900 border border-amber-500/50 rounded-2xl p-4 shadow-2xl shadow-black/50 hover:border-amber-400 transition";
        el.innerHTML =
            '<div class="flex items-start gap-3">' +
                '<div class="w-10 h-10 shrink-0 rounded-xl bg-amber-500 text-stone-950 flex items-center justify-center"><i class="fa-solid fa-bell"></i></div>' +
                '<div class="flex-1 min-w-0">' +
                    '<p class="text-sm font-bold text-amber-400">Có đơn hàng mới!</p>' +
                    '<p class="text-sm text-stone-100 font-semibold truncate">' + esc(don.maDon) + ' · ' + esc(don.hoTen) + '</p>' +
                    '<p class="text-xs text-stone-400">' + esc(don.tongTien) + ' · ' + esc(don.trangThai) + ' · bấm để xử lý</p>' +
                '</div>' +
                '<button type="button" data-dong-popup class="w-7 h-7 shrink-0 rounded-full text-stone-500 hover:text-stone-200 hover:bg-stone-800" aria-label="Đóng">×</button>' +
            '</div>';
        el.querySelector("[data-dong-popup]").addEventListener("click", function (e) { e.preventDefault(); el.remove(); });
        khung.prepend(el);
        while (khung.children.length > 4) khung.lastElementChild.remove();
    }

    function thongBaoHeDieuHanh(danhSach) {
        if (!("Notification" in window) || Notification.permission !== "granted") return;
        var don = danhSach[0];
        var noiDung = danhSach.length > 1
            ? danhSach.length + " đơn mới, mới nhất " + don.maDon + " · " + don.hoTen
            : don.maDon + " · " + don.hoTen + " · " + don.tongTien;
        try {
            var tb = new Notification("ThaiBeer: có đơn hàng mới", { body: noiDung, tag: "don-moi-" + don.id });
            tb.onclick = function () { window.focus(); window.location.href = "/quan-tri/don-hang/" + don.id; };
        } catch (e) {
            // Chrome trên Android không cho tạo Notification trực tiếp: dùng chuông + rung + popup
        }
    }

    // ---------- Hỏi server ----------
    function kiemTra() {
        var sauId = docId();
        fetch("/quan-tri/don-hang/kiem-tra-don-moi" + (sauId === null ? "" : "?sauId=" + sauId), { headers: { "Accept": "application/json" }, cache: "no-store" })
            .then(function (r) { if (!r.ok || r.redirected) throw new Error("HTTP " + r.status); return r.json(); })
            .then(function (kq) {
                capNhatSoDo(kq.soCanXuLy);
                if (sauId === null) { ghiId(kq.idLonNhat); return; } // lần đầu mở: chỉ ghi nhớ, không báo đơn cũ
                if (kq.idLonNhat > (docId() || 0)) ghiId(kq.idLonNhat);
                if (!kq.donMoi || !kq.donMoi.length) return;
                soChuaXem += kq.donMoi.length;
                capNhatTieuDe();
                kq.donMoi.slice().reverse().forEach(hienPopup);
                keuChuong();
                thongBaoHeDieuHanh(kq.donMoi);
                document.dispatchEvent(new CustomEvent("thaibeer:don-moi", { detail: kq }));
            })
            .catch(function () { /* mất mạng / phiên đăng nhập hết hạn: thử lại ở lần sau */ });
    }

    document.addEventListener("visibilitychange", function () {
        if (!document.hidden) { soChuaXem = 0; capNhatTieuDe(); kiemTra(); }
    });

    // ---------- Nút "Bật báo đơn mới" ----------
    function hienNutBatThongBao() {
        var nut = document.getElementById("nutBatThongBao");
        if (!nut || !("Notification" in window) || Notification.permission !== "default") return;
        nut.classList.remove("hidden"); nut.classList.add("inline-flex");
        nut.addEventListener("click", function () {
            Notification.requestPermission().then(function (quyen) {
                if (quyen !== "default") { nut.classList.add("hidden"); nut.classList.remove("inline-flex"); }
            });
        });
    }

    function batDau() {
        hienNutBatThongBao();
        kiemTra();
        setInterval(kiemTra, CHU_KY_MS);
    }

    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", batDau);
    else batDau();

    // Cho phép test / trang khác gọi kiểm tra ngay
    window.BaoDonMoiThaiBeer = { kiemTra: kiemTra };
})();
