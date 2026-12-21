# DriftWin · экспериментальная архитектура

Rust x64 и windows-sys. Композицию проверяем через DWM, ввод через Win32, контакты через Precision Touchpad. Геометрия камеры остаётся независимой от Win32. Окончательный стек зависит от результатов §11.

Оригиналы остаются на месте. Только явное добавление источников. Прототип не записывает кадры, не меняет стили чужих окон, не устанавливает хуки и не подменяет системный курсор.

## Выводы из референсов

| Проект | Устройство и границы применимости | Код и лицензия |
|---|---|---|
| [DriftWM](https://github.com/malbiruk/driftwm) | Композитор Wayland на Rust со Smithay. Разделяет backend, ввод, раскладку, состояние и вывод. Независимые камеры смотрят на общий мир. В [canvas.rs](https://github.com/malbiruk/driftwm/blob/main/src/canvas.rs) переносимы идеи прямого и обратного преобразования, якоря масштаба и затухания скорости. Типы геометрии зависят от Smithay, верхняя граница исходного зума 1.0. Управление поверхностями и фокусом опирается на полномочия композитора. | GPL-3.0-or-later. Самостоятельная реализация формул без переноса исходников. |
| [WinCanvas](https://github.com/sermtech/wincanvas) | Rust, DWM, Direct2D, DirectWrite. В режиме закрепления открывает доступ к исходному окну в натуральную величину через отверстие. Это не решает задачу §4.3. | MIT |
| [Deskspace](https://github.com/djekanovic/Deskspace) | По README отдельный обзор на DWM и переход к окну двойным кликом. Внутреннюю реализацию подтвердить нельзя. | В открытом дереве README и assets, разрешения на перенос исходников не найдено. |
| [InfiniteDesktop](https://github.com/RRZHD/infinite-desktop) | В §2 нет URL, за основу взят одноимённый Windows-проект RRZHD. C++, SetWindowPos и обзорная миникарта. Ввод в масштабе 1:1. | MIT |

Чужой код не переносился. В Cargo.lock только windows-sys и windows-link из проекта [windows-rs](https://github.com/microsoft/windows-rs), MIT или Apache-2.0. Сборка из локального кеша.

## Путь кадра

- `src/lib.rs` хранит положение камеры и масштаб в f64. Из мировой координаты вычитается начало камеры, результат умножается на масштаб. Для обратной проекции используется фактический округлённый прямоугольник. Граница справа и снизу исключается. Ограничение масштаба стенда 5–400%, координаты камеры не зажаты.
- `src/source.rs` регистрирует по одной [связи DWM](https://learn.microsoft.com/en-us/windows/win32/dwm/thumbnail-ovw) на пару окон верхнего уровня. Рисует в видимой области под панелью. Обрезка целочисленная, у края возможна погрешность. Раз в 500 мс проверяет размер, PID, поток, видимость и сворачивание. Drop освобождает регистрацию.
- `src/paint.rs` рисует панель и сетку GDI по запросу. Содержимое окон обновляет DWM. Приложение не копирует пиксели документов в собственные буферы. В тесте считывается цвет одной точки на специально созданной полосе без сохранения изображения.
- `src/main.rs` обслуживает один поток Win32 с [Per-Monitor V2](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows). Горячие клавиши и захват привязаны к процессу. При штатном выходе снимаются явно. При аварии не требуется возвращать координаты окон. Изменения документов и порядок активации не откатываются.

## Путь ввода

- `src/input.rs` определяет источник, переводит точку из проекции в экранные координаты оригинала, затем в клиентские координаты дочернего HWND. Для колеса нужны экранные координаты. Пара нажатие/отпускание направляется тому же получателю. Запрос активации выполняется через [SetForegroundWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow). Клавиатуру получает фактический фокус Windows.
- [PostMessageW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postmessagew) подчиняется UIPI. Постановка события в очередь не обновляет глобальную позицию, аппаратное состояние кнопки или внутреннее дерево элементов WPF. [SetCapture](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setcapture) не гарантирует захват другого процесса. [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput) работает на уровне общего потока ввода и также ограничен UIPI. Подмена позиции курсора нарушила бы независимость.
- `src/touchpad.rs` динамически разрешает [регистрацию](https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/registertouchpadcapable) и [чтение кадра](https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/getpointertouchpadinfo) в User32. Для PT_TOUCHPAD берёт два ptHimetricLocation, смещение центра и отношение расстояний. ptPixelLocation фиксирует якорь. Повторный frameId пропускается. Обработанный поток не передаётся DefWindowProc во избежание повторной генерации колеса. При недоступности API индикатор показывает ошибку. Однопальцевое управление курсором остаётся системным.

## Альтернативы и открытые вопросы

[Windows Graphics Capture](https://learn.microsoft.com/en-us/windows/uwp/audio-video-camera/screen-capture) с Direct3D 11 даёт доступ к текстурам, [DirectComposition](https://learn.microsoft.com/en-us/windows/win32/directcomp/architecture-and-components) — к дереву визуальных преобразований. Стоит проверить для сложной обрезки и точного контроля кадров. Обе технологии требуют отдельной маршрутизации ввода. [Raw Input](https://learn.microsoft.com/en-us/windows/win32/inputdev/about-raw-input) позволяет наблюдать отдельные устройства, но сам по себе не отменяет системную обработку жеста. [Direct Manipulation](https://learn.microsoft.com/en-us/windows/win32/directmanipulation/direct-manipulation-portal) подходит для распознавания преобразований области просмотра. [TouchpadGesturesController](https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/touchpadgesturescontroller) предназначен для глобальных жестов с тремя и более контактами. Эти альтернативы изучены по документации, в прототип не включены.

Для нескольких мониторов можно проецировать общий мир либо через разные начала одной камеры с учётом физических смещений, либо через отдельную камеру на каждый дисплей. До проверки §4.2–4.3 модель нескольких дисплеев не реализуется.
