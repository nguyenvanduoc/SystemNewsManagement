# Dựng lại CSS Tailwind: wwwroot/css/tailwind.min.css (trang khách) và wwwroot/css/admin.min.css (trang Quản trị).
# Chạy mỗi khi thêm class Tailwind mới vào file .cshtml (trước khi Publish).
# Yêu cầu: Node.js (https://nodejs.org) - lần đầu npx sẽ tự tải tailwindcss 3.4.17.
#   powershell -ExecutionPolicy Bypass -File Scripts\build-css.ps1
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
npx --yes tailwindcss@3.4.17 -c tailwind.config.js -i Styles/tailwind.input.css -o wwwroot/css/tailwind.min.css --minify
npx --yes tailwindcss@3.4.17 -c tailwind.admin.config.js -i Styles/admin.input.css -o wwwroot/css/admin.min.css --minify
Write-Host "Da dung xong wwwroot/css/tailwind.min.css va wwwroot/css/admin.min.css" -ForegroundColor Green
