/*
 * Trình soạn thảo HTML cho trang Quản trị (nội dung sản phẩm, bài viết): Jodit 4 (giấy phép MIT, tự host ở wwwroot/lib/jodit).
 * Thay CKEditor 4.22 (đã hết hỗ trợ, có lỗ hổng; các bản 4.23+ phải trả phí).
 * - Tự gắn vào mọi <textarea class="ckeditor-editor"> (giữ tên class cũ để không phải sửa view) hoặc #NoiDungChiTiet.
 * - Soạn trong iframe để CSS Tailwind của trang Quản trị không làm sai định dạng nội dung (danh sách, tiêu đề...).
 * - Giữ nguyên HTML của bài cũ soạn bằng CKEditor 4 (Jodit không tự lọc bỏ thẻ / style lạ).
 */
(function () {
    "use strict";

    // Bản dịch tiếng Việt cho các nút / hộp thoại hay dùng (Jodit không có sẵn tiếng Việt)
    var tiengViet = {
        "Type something": "Nhập nội dung…",
        "Bold": "In đậm", "Italic": "In nghiêng", "Underline": "Gạch chân", "Strike through": "Gạch ngang",
        "Insert Unordered List": "Danh sách dấu chấm", "Insert Ordered List": "Danh sách đánh số",
        "Font family": "Phông chữ", "Font size": "Cỡ chữ", "Fill color or set the text color": "Màu chữ / màu nền",
        "Background": "Nền", "Insert format block": "Kiểu đoạn", "Normal": "Bình thường",
        "Heading 1": "Tiêu đề 1", "Heading 2": "Tiêu đề 2", "Heading 3": "Tiêu đề 3", "Heading 4": "Tiêu đề 4", "Quote": "Trích dẫn", "Code": "Mã",
        "Align": "Căn lề", "Align Left": "Căn trái", "Align Center": "Căn giữa", "Align Right": "Căn phải", "Align Justify": "Căn đều",
        "Insert link": "Chèn liên kết", "Unlink": "Bỏ liên kết", "URL": "Địa chỉ", "Text": "Chữ hiển thị", "Open in new tab": "Mở ở tab mới", "No follow": "No follow",
        "Insert Image": "Chèn ảnh", "Image URL": "Địa chỉ ảnh", "Alternative text": "Mô tả ảnh", "Insert": "Chèn", "Upload": "Tải lên", "Drop image": "Thả ảnh vào đây", "or click": "hoặc bấm",
        "Insert table": "Chèn bảng", "Insert Horizontal Line": "Kẻ ngang", "Insert video": "Chèn video",
        "Undo": "Hoàn tác", "Redo": "Làm lại", "Clear Formatting": "Xóa định dạng", "Change mode": "Xem mã HTML",
        "Open in fullsize": "Toàn màn hình", "Select all": "Chọn tất cả", "Copy format": "Sao chép định dạng",
        "Paste as HTML": "Dán dạng HTML", "Keep": "Giữ nguyên", "Clean": "Làm sạch", "Insert as Text": "Dán chữ thuần", "Insert only Text": "Chỉ dán chữ",
        "Cancel": "Hủy", "Save": "Lưu", "Edit": "Sửa", "Delete": "Xóa", "Apply": "Áp dụng", "Remove": "Xóa",
        "Superscript": "Chỉ số trên", "Subscript": "Chỉ số dưới", "Indent": "Thụt vào", "Outdent": "Thụt ra",
        "Chars: %d": "Ký tự: %d", "Words: %d": "Từ: %d", "Special characters": "Ký tự đặc biệt", "Print": "In", "Preview": "Xem trước",
        "Find": "Tìm", "Replace": "Thay thế", "Search for": "Tìm", "Replace with": "Thay bằng",
        "Add column before": "Thêm cột trước", "Add column after": "Thêm cột sau", "Add row above": "Thêm hàng trên", "Add row below": "Thêm hàng dưới",
        "Delete table": "Xóa bảng", "Delete row": "Xóa hàng", "Delete column": "Xóa cột", "Empty cell": "Xóa nội dung ô", "Merge": "Gộp ô", "Split": "Tách ô",
        "Image properties": "Thuộc tính ảnh", "Width": "Rộng", "Height": "Cao", "Title": "Tiêu đề", "Link": "Liên kết", "Margins": "Lề", "Styles": "Kiểu", "Classes": "Lớp CSS",
        "Paste from Word": "Dán từ Word", "Do you want to keep this formatting?": "Giữ định dạng khi dán?"
    };

    // Kiểu chữ BÊN TRONG khung soạn (iframe): nền tối dễ nhìn, định dạng giống trang khách (danh sách, tiêu đề, bảng)
    var cssNoiDung =
        "body{background:#0c0a09;color:#f5f5f4;font:15px/1.7 'Plus Jakarta Sans',Arial,sans-serif;padding:12px 16px;margin:0}" +
        "a{color:#fbbf24}img{max-width:100%;height:auto}table{border-collapse:collapse;width:100%}" +
        "td,th{border:1px solid #57534e;padding:6px 8px}h1,h2,h3,h4{color:#fff;line-height:1.3}" +
        "blockquote{border-left:3px solid #f59e0b;margin:0;padding-left:12px;color:#d6d3d1}ul,ol{padding-left:24px}";

    function ganTrinhSoan() {
        if (typeof window.Jodit === "undefined") return;
        window.Jodit.lang.vi = Object.assign({}, window.Jodit.lang.vi || {}, tiengViet);

        document.querySelectorAll("textarea.ckeditor-editor, textarea#NoiDungChiTiet").forEach(function (o) {
            if (o.dataset.daGanTrinhSoan) return;
            o.dataset.daGanTrinhSoan = "1";
            var trinhSoan = window.Jodit.make(o, {
                language: "vi",
                theme: "dark",
                height: 420,
                minHeight: 280,
                iframe: true,
                iframeStyle: cssNoiDung,
                toolbarAdaptive: false, // luôn hiện đủ nút đã chọn (tự rút gọn sẽ giấu nút "Xem mã HTML" vào menu …)
                toolbarSticky: false,
                showCharsCounter: true,
                showWordsCounter: true,
                showXPathInStatusbar: false,
                hidePoweredByJodit: true,
                // Dán: giữ HTML như CKEditor cũ (không hỏi mỗi lần); dán từ Word thì làm sạch định dạng rác
                askBeforePasteHTML: false,
                askBeforePasteFromWord: false,
                defaultActionOnPaste: "insert_as_html",
                defaultActionOnPasteFromWord: "insert_clear_html",
                // Không có máy chủ nhận ảnh trong trình soạn: chèn ảnh bằng địa chỉ (ảnh tải lên ở ô "Ảnh" của form),
                // KHÔNG nhúng ảnh base64 vào HTML (làm database phình to)
                uploader: { insertImageAsBase64URI: false },
                filebrowser: { ajax: { url: "" } },
                buttons: [
                    "source", "|", "bold", "italic", "underline", "strikethrough", "eraser", "|",
                    "paragraph", "font", "fontsize", "brush", "|",
                    "ul", "ol", "outdent", "indent", "align", "|",
                    "link", "image", "video", "table", "hr", "symbols", "|",
                    "undo", "redo", "fullsize"
                ],
                removeButtons: ["file", "about"]
            });
            // Bảo đảm textarea có nội dung mới nhất trước khi gửi form
            if (o.form) o.form.addEventListener("submit", function () {
                if (typeof trinhSoan.synchronizeValues === "function") trinhSoan.synchronizeValues();
                o.value = trinhSoan.value;
            });
        });
    }

    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", ganTrinhSoan);
    else ganTrinhSoan();
})();
