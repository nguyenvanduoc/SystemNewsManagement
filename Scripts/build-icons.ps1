# Dựng lại bộ icon Font Awesome rút gọn cho trang khách (wwwroot/lib/fontawesome).
# Chạy mỗi khi dùng icon Font Awesome MỚI trong Views/ hoặc wwwroot/js/ (trước khi Publish).
# Yêu cầu: Node.js (https://nodejs.org). Lần đầu sẽ tự tải công cụ vào Scripts\.icon-build (đã có trong .gitignore).
#   powershell -ExecutionPolicy Bypass -File Scripts\build-icons.ps1
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
$congCu = Join-Path $PSScriptRoot ".icon-build"
if (-not (Test-Path (Join-Path $congCu "node_modules\subset-font"))) {
    New-Item -ItemType Directory -Force -Path $congCu | Out-Null
    npm install --prefix $congCu --no-save --no-audit --no-fund subset-font@2 "@fortawesome/fontawesome-free@6.5.2"
}
node Scripts/build-icons.mjs $congCu
Write-Host "Da dung xong wwwroot/lib/fontawesome" -ForegroundColor Green
