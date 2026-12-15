# Установка приложения в C:\Program Files\ASCON\KOMPAS-3D v22\Libs\TextSearch
# (обычная установка сторонних приложений КОМПАСа; нужен UAC).
# Запуск: powershell -NoProfile -ExecutionPolicy Bypass -File install_libs.ps1
$src  = 'D:\С#\kompas-text-search\deploy'
$dst  = 'C:\Program Files\ASCON\KOMPAS-3D v22\Libs\TextSearch'
$files = 'KompasTextSearch.dll','KompasTextSearch.res.dll','KompasTextSearch.xml','KompasLibrary.dll'
$inner = "New-Item -ItemType Directory -Force -Path '$dst' | Out-Null; " +
         ($files | ForEach-Object { "Copy-Item '$src\$_' '$dst\' -Force" }) -join '; '
Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-Command', $inner
foreach ($f in $files) { if (-not (Test-Path "$dst\$f")) { Write-Host "ОШИБКА: $f не скопирован"; exit 1 } }
Write-Host "Установлено в $dst"
