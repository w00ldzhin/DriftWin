# Воспроизведение лаборатории

**Подтверждено программно.** Из корня DriftWin в PowerShell. Использованы установленные Rust/MSVC, Windows SDK с IncludeSecondaryWindows, x64 csc .NET Framework, Node.js 26 и nvidia-smi для Compare.ps1. Сценарии не устанавливают ПО. По умолчанию достаточно пересчёта без окон.

~~~powershell
$p = 'Research/Stage_1.6'
node "$p/score.test.cjs"
node "$p/replay.test.cjs"
node "$p/dual.test.cjs"
node "$p/../Stage_1.5.2/analyze.test.cjs"
node "$p/verify.cjs"
node "$p/summarize.cjs"
node "$p/summarize.cjs" --graph
node "$p/workspace.cjs"
node "$p/pairs.cjs"
node "$p/pairs.cjs" --prime
~~~

[Повтор расчёта прогноза](replay.cjs) без аргумента перезаписывает data/prediction.csv из сохранённой траектории. Для сравнения с исходным файлом использовать git diff. Ключ --export у измерительных анализаторов заменяет эталонные данные последними локальными сериями. Для чтения опубликованных данных он не нужен.

## Автоматическая проверка с тестовыми окнами

**Подтверждено программно.** Нужен свободный локальный сеанс Windows и подходящее разрешение, для Pairs от 1700×720 рабочей области. Лаборатория использует собственную папку target. При отсутствии старого пробника собрать его из прежних исходников, затем собрать новую лабораторию. Скрипт сборки C++ ожидает установленный Visual Studio 18 Insiders. Запускать последовательно в отдельном процессе PowerShell, чтобы CARGO_TARGET_DIR остался локальным для процесса. Recovery.ps1 заменяет data/recovery.csv новыми измерениями, поэтому полный повтор лучше выполнять в отдельной рабочей копии.

~~~powershell
$p = 'Research/Stage_1.6'
$bin = 'target/stage16/stage15/build/release'
if (!(Test-Path 'target/stage152/stage15/build/release/Capture152.dll')) {
    New-Item -ItemType Directory -Force 'target/stage152/stage15/build/release' | Out-Null
    & "$p/../Stage_1.5.2/BuildCapture.cmd"
    if ($LASTEXITCODE) { throw 'capture' }
}
& "$p/Build.ps1"
& "$p/BuildScene.cmd"
if ($LASTEXITCODE) { throw 'scene' }
& "$p/Run.ps1" -Test Smoke
& "$p/Run.ps1" -Test Check
& "$p/Compare.ps1" -Test Compare
& "$p/Compare.ps1" -Test Graph
& "$p/Compare.ps1" -Test Workspace
& "$p/Compare.ps1" -Test Pairs
& "$p/Compare.ps1" -Test Prime
& "$p/Recovery.ps1"
& "$bin/Isolate.exe" --rays
~~~

**Частично подтверждено.** Smoke проверяет и адресную последовательность, и луч через отверстие. При перекрытии он может завершиться с ошибкой hit даже при корректной доставке адресных сообщений. В таком случае разбирать visibility.csv и report.json, не повышать приоритет окна над приложениями пользователя. Check проверяет принудительный подъём собственного источника. Recovery специально завершает свои тестовые процессы. Isolate без --rays воспроизводит отдельную заблокированную попытку WGC. Не использовать как обязательный положительный тест.

**Подтверждено программно.** На каждый запуск создаётся каталог Drift15-* под target/stage16/stage15. worker проверяет маркер STOP в родительской папке, собственные таймеры и живой watchdog. Для отмены создать пустой файл target/stage16/stage15/STOP. До нового запуска убедиться, что отмена снята владельцем. Проверять result.csv и clean, для сохранившегося окна также restored. Локальные исходные журналы имеют служебные метки, идентификаторы процессов, HWND и QPC. Их нельзя добавлять в Git. Для публикации используются только отобранные поля. [Физический сценарий](PHYSICAL_VERIFICATION.md) отделён и не запускается этим списком.
