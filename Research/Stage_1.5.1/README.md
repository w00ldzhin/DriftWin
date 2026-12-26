# DriftWin 1.5.1

[Итог](FINAL_REPORT.md) · [Формулы](MODEL.md) · [Композиция](COMPOSITION.md) · [Стенд на будущее](MANUAL.md)

Оригинал — 99ed716. Работать из корня в PowerShell. Данные основных серий лежат в data, отдельная модель в race.csv. Исходные временные каталоги не нужны для их проверки.

```powershell
$p = 'Research/Stage_1.5.1'
node "$p/verify.cjs"
& "$p/Build.ps1"
& "$p/Run.ps1" -Test Smoke
```

Первые две строки не открывают окон. Build.ps1 использует кеш Rust, компилятор .NET Framework x64 и существующие Native.cs, Pad.cs. Cargo.toml подключает неизменённый guard из 1.5. Ожидаемый путь бинарных файлов target/stage151/stage15/build/release выбран для работы этого guard. Не переносить бинарные файлы из него по отдельности. Smoke использует одноразовые окна, математические точки и безусловный таймаут. Не запускает физический сбор. На экране могут появляться тестовые окна.

## Повтор отдельных опытов

```powershell
& "$p/Run.ps1" -Test Hit -Repeat 2
& "$p/Run.ps1" -Test Transfer -Repeat 3
& "$p/Run.ps1" -Test Composition -Repeat 3
& "$p/Run.ps1" -Test Threshold -Repeat 3
& "$p/Run.ps1" -Test Swap -Repeat 3
& "$p/Run.ps1" -Test Repair -Repeat 3
& "$p/Run.ps1" -Test Bridge -Repeat 3
& "$p/Run.ps1" -Test Occluded -Repeat 3
# Только при проверенной видимости тестовых окон
& "$p/Run.ps1" -Test Aperture -Repeat 3
# Необязательный опыт с собственным окном, локальный MSVC и SDK
& "$p/BuildCapture.cmd"
& "$p/Run.ps1" -Test Capture -Repeat 3
```

Не запускать серии одновременно. Использовать свободный экран не менее 1450×660 рабочих пикселей. В указанной системе Windows 11 26100, масштаб 150%. Скрипт Capture требует установленный MSVC 18 Insiders, Windows SDK с C++/WinRT, аппаратную D3D11 и доступный WGC. Скрипт ничего не устанавливает. Не использовать сохранённый DLL от другой версии. При другой конфигурации пропустить этот опыт. Capture151.dll — локальная библиотека программы Trial.exe, она не загружается в чужой процесс. Экранные визуальные проверки прекратить, если контрольные точки вне тестовых окон.

Наблюдатель создаёт два собственных процесса. Перед размещением проверяет живой Child, PID и уникальную метку окна. Сохраняет исходные границы, контролирует таймаут, проверяет освобождение захвата и фактический возврат позиции. Жёсткий предел работника bench — 50 секунд, получателя — 59 секунд. Файл target/stage151/stage15/STOP останавливает текущую серию и блокирует следующие. Данные текущего запуска лежат в напечатанном каталоге. В репозиторий перенесены только лабораторные числовые результаты и фиксированные категории. Не публиковать каталоги guard и логи пользователя.

## Схема архива

* [race.csv](race.csv) — режим задержки, разворот и seed. Симулятор [race.rs](src/bin/race.rs) создаёт строки в stdout. После Build.ps1 можно повторить командой `& ./target/stage151/stage15/build/release/race.exe`. Координатная математика в [lib.rs](src/lib.rs).
* [hit.csv](data/hit.csv) — recipient 1 означает цель, 0 означает хост, −1 иной ответ. error −1 при отсутствии попадания. [send.csv](data/send.csv) и [delivery.csv](data/delivery.csv) связываются по run, policy, schedule, path. Коды policy 0 последний и 1 снимок события, schedule 0 барьер, 1 задержка, 2 лимит. edge 0/1/2 — DOWN/MOVE/UP. observed 0 нет действия, 1/2/3 соответствующий callback. Поле age показывает разность номеров, lagUs измерено через QPC. [pilot.csv](data/pilot.csv) содержит первую версию наблюдения MOVE.
* [composition.csv](data/composition.csv), [threshold.csv](data/threshold.csv), [swap.csv](data/swap.csv), [repair.csv](data/repair.csv), [bridge.csv](data/bridge.csv), [occluded.csv](data/occluded.csv) — коды цветов в COMPOSITION.md. [aperture.csv](data/aperture.csv) — первая серия без валидных проб из f02c596. [visibility.csv](data/visibility.csv) — контрольная остановка, код −1 означает точку вне набора собственных окон.
* [capturePilot.csv](data/capturePilot.csv), [capture.csv](data/capture.csv), [wgc-init.csv](data/wgc-init.csv) — фазы WGC, op 0 закрыть popup, 1 открыть, 3 зелёный, 4 синий. elapsedUs от команды формы, ordinal 0 — нет кадра. Номер run присваивается в хронологическом порядке внутри серии. У числовых логов Smoke QPC вычтено начало соответствующего прогона. Три отчёта в [data](data), первый подготовительный запуск без автоматической оценки присутствует только в guard.csv.
* [guard.csv](data/guard.csv) — все завершённые запуски программы-наблюдателя в порядке создания. [verify.cjs](verify.cjs) проверяет сохранённые данные и вызывает [тесты анализатора](analyze.test.cjs). Проверки архива не задают обязательные пороги для других компьютеров.

Контрольные точки и ограничения по порядку зафиксированы в [PROGRESS.md](../../PROGRESS.md). Перечень коммитов — `git log --reverse --oneline 99ed716..HEAD`, изменённых файлов — `git diff --name-only 99ed716..HEAD`.
