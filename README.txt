BregovarVPN 0.3.0 • Windows x64

Выберите один EXE. Full содержит .NET, Lite требует .NET Desktop Runtime 10 x64.
Обе версии содержат sing-box 1.14.10. Отдельно скачивать ядро на клиент не требуется.
Храните EXE в защищённом каталоге. Запустите от имени администратора, выберите egor-windows.json.
Используйте только свой профиль VLESS с IP сервера. Не передавайте его другим.
Путь к профилю и правила сохраняются в %LOCALAPPDATA%\BregovarVPN\settings.json.
При подключении ядро извлекается во временный каталог в Program Files. Приложение проверяет
конфигурацию, передаёт её через stdin и удаляет ядро при штатном отключении.
Статус запуска процесса не гарантирует доступность сервера. Проверьте внешний IP.
DNS локальный, локальная сеть подключается напрямую, при разрыве возможен прямой трафик.
Новые правила применяются после повторного подключения.

Сборка в PowerShell 7 с .NET 10 SDK из корня проекта
./Fetch-Core.ps1
dotnet publish windows/BregovarVPN.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
Сборка проверяет SHA-256 по метаданным официального релиза GitHub.
sing-box © nekohasekai, GPLv3+. Отдельный процесс, без изменений.
https://github.com/SagerNet/sing-box/tree/v1.14.10
https://github.com/SagerNet/sing-box/blob/v1.14.10/LICENSE
