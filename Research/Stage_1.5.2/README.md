# DriftWin · лаборатория 1.5.2

[Заключение и измерения](FINAL_REPORT.md) · [Математика](PROOF.md) · [Контракты](API.md) · [Ручной протокол](MANUAL.md)

## Проверка сохранённых результатов

Из корня DriftWin, PowerShell 7, установленный Rust и Node с Object.groupBy. Команды ниже не открывают окон и не эмулируют мышь.

```powershell
$p='Research/Stage_1.5.2'
$m="$p/Cargo.toml"
$env:CARGO_TARGET_DIR=Join-Path $PWD 'target/stage152/stage15/build'
cargo fmt --manifest-path $m --check
cargo test --offline --locked --manifest-path $m
cargo clippy --offline --locked --manifest-path $m --all-targets -- -D warnings
cargo build --offline --locked --release --manifest-path $m
node "$p/analyze.test.cjs"
node "$p/verify.cjs"
& "$env:CARGO_TARGET_DIR/release/proof.exe"
& "$env:CARGO_TARGET_DIR/release/stress.exe"
```

**Подтверждено.** Последние две команды печатают CSV. Колонки, зависящие от планирования потоков, меняются. Сводка verify читает архив этой серии, проверяет инварианты и отдельно сообщает отрицательный результат Smoke. Старая функция parse читает числа и категории без запятых внутри полей. Скрипт не измеряет физическую доставку.

## Оконные прогоны

Windows 11 x64, установленный .NET Framework 4.x, MSVC с C++20 и Windows SDK, для внешних счётчиков nvidia-smi. BuildCapture.cmd ссылается на локальную установку Visual Studio 18 Insiders. Из предыдущих этапов используются guard.rs, Composition.cs, Native.cs, Pad.cs, парсер CSV и библиотека routes151 для перекрёстной проверки. Их исходники остаются без изменений. Установка ПО не требуется на исследованной машине.

```powershell
& "$p/Build.ps1"
& "$p/BuildCapture.cmd"
& "$p/Run.ps1" -Test Edit -Repeat 3
& "$p/Run.ps1" -Test Close -Repeat 3
& "$p/Measure.ps1" -Repeat 3
& "$p/Run.ps1" -Test Burst -Repeat 3
& "$p/Run.ps1" -Test Direct -Repeat 3
& "$p/Run.ps1" -Test Peers -Repeat 3
& "$p/Run.ps1" -Test Smoke
```

**Подтверждено.** Measure запускает Layers с наблюдением GPU. Локальные каталоги target/stage152/stage15/Drift15-* содержат результат guard и исходные CSV. Сравнивать группы одного запуска по номеру group. Вывод GPU сопоставляется по интервалам UTC, в публикуемых файлах часы удалены. Для новой серии можно выполнить Export.ps1 **в отдельной рабочей копии**. Скрипт заменяет табличные данные основных серий последними тремя прогонами каждой категории, проверяя порядок и guard. Сохранённые пилотные опыты, старый guard.csv и Smoke не заменяются. Не смешивать архивы. Прерванная или скрытая серия может быть неполной. В режиме видимого экрана используется контрольная точка только при проверке собственного HWND до и после чтения. Иначе доступен WGC собственного окна. Ни одно изображение не сохраняется. Порог доступной площади для Layers и Burst 1400×720.

**Подтверждено.** В Run.ps1 каждый опыт стартует через независимый guard152. Код завершения 52 соответствует исключению испытателя, 63 предусмотрен только для выхода созданной фикстуры в Close. Для отмены служит target/stage152/stage15/STOP. Повторный запуск при наличии STOP заблокирован. Physical исключён из автономной последовательности. Не передавать локальные журналы пользователя в Git. Тесты с физическими устройствами перечислены [отдельно](MANUAL.md).

## Что изменено

| Коммит | Назначение |
| --- | --- |
| 5876603 | Cargo.toml, Cargo.lock, src/lib.rs и src/bin/proof.rs, PROOF.md, data/proof.csv |
| ba36eb4 | src/bin/stress.rs, data/stress.csv |
| c8671b8 | Build.ps1, Run.ps1, Trial.cs, Edit.cs, data/edit*.csv |
| e9937a7 | Layers.cs, Capture.cpp, BuildCapture.cmd, Measure.ps1, Export.ps1, verify.cjs, data/layers.csv, metrics.csv, gpu.csv, crash.csv |
| 79a87c0 | Burst.cs и data/burst.csv |
| 503ab83 | Physical.ps1, Stand.cs, Telemetry.cs, analyze.cjs, analyze.test.cjs, data/smoke* |
| 67ff395 | Direct.cs, Routes.cpp, data/direct.csv, data/peers.csv, обновления сборки и запуска |
| f950c94 | API.md, MANUAL.md, data/guard.csv и проверки архива |
| Итог | README.md, FINAL_REPORT.md и журнал PROGRESS.md, который обновлялся во всех контрольных точках |

Точный список по каждому коммиту доступен через `git log --oneline --name-only aa70837..HEAD`. У всех новых файлов префикс Research/Stage_1.5.2, журнал лежит в корне.
