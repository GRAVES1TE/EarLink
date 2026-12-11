<div align="center">

# EarLink

**Нативная open-source утилита для Windows 10/11 с поддержкой Apple AirPods — мониторинг заряда BLE, перехват Bluetooth A2DP в один клик и защита стереозвука (Hands-Free Guard)**

[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=flat-square&logo=windows)](https://github.com/GRAVES1TE/EarLink)
[![.NET](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/License-MIT-30D158?style=flat-square)](LICENSE)

</div>

---

## Возможности

**EarLink** написан на чистом **C# / .NET 8 + WPF** без тяжёлых обёрток (Electron / WebView2) и работает из коробки на Windows 10/11 без установки сторонних драйверов и без отключения Secure Boot.

- **Мониторинг заряда по BLE Continuity (`0x004C` / `0x07`):** живое отображение заряда левого наушника, правого наушника и кейса + статус зарядки и крышки.
- **Подключение и перехват в один клик:** нативное переподключение спаренных Bluetooth-наушников с другого устройства через драйвер Windows `BthA2dp.sys` (`KSPROPERTY_ONESHOT_RECONNECT`) + автоматический перевод аудиовыхода Windows.
- **Всплывающая карточка при открытии кейса:** появляется при открытии крышки и автоматически скрывается в полноэкранных играх (`SHQueryUserNotificationState`).
- **Двухуровневая защита от Hands-Free (HFP):**
  - **Мягкая (по умолчанию, без прав администратора):** отслеживает Windows Core Audio и удерживает выбранный микрофон ПК, не давая звуку упасть из стерео A2DP в моно 16 кГц.
  - **Жёсткая (опционально, разовый UAC):** полностью отключает профиль Hands-Free в диспетчере устройств для 100% защиты в Discord и браузерах.
- **Интерфейс в стиле iOS 26 (OLED Dark / Light):** бесшовный кастомный заголовок окна (`WindowChrome` + DWM скругление углов Windows 11), плавные быстрые анимации (`160–210 мс`), системный трей с динамическим кольцом заряда, автозапуск Windows и сохранение настроек в JSON.

---

## Поддерживаемые устройства

| Модель | BLE-заряд (L / R / Case) | Карточка кейса | Подключение A2DP / HFP-защита |
|---|---|---|---|
| **AirPods Pro 2 (USB-C / Lightning)** | Да *(проверено на железе)* | Да | Да |
| **AirPods Pro (1-го поколения)** | Да | Да | Да |
| **AirPods 4 / AirPods 4 (ANC)** | Да | Да | Да |
| **AirPods (1 / 2 / 3-го поколения)** | Да | Да | Да |
| **AirPods Max (Lightning / USB-C)** | Да | — | Да |

---

## Архитектура

Решение разделено на независимые слои:

```text
EarLink.sln
├── src/
│   ├── EarLink.Core/        # Модели состояния, контракты (IBleMonitor, IAapTransport, IAudioController), JSON-настройки
│   ├── EarLink.Bluetooth/   # WinRT BLE Continuity парсер, AES-128 IRK RPA-резолвер, DPAPI-хранилище, AAP-кодек и зонд
│   ├── EarLink.Audio/       # Windows Core Audio (IPolicyConfig), BthA2dp reconnect, HFP-guard, WinRT SMTC автопауза
│   ├── EarLink.App/         # WPF-приложение (iOS 26 OLED/Light UI, Tray Flyout, Case Popup, MainWindow)
│   └── EarLink.Spike/       # CLI-утилита для живой диагностики BLE, IRK, AAP и Core Audio
└── tests/
    └── EarLink.Tests/       # xUnit-тесты парсера Continuity (включая реальные HEX-дампы), IRK, AAP и автопаузы
```

> **Примечание про управление ANC, Прозрачность и автопаузу по датчику уха (Уровень 2 — AAP / L2CAP `0x1001`):**
> Windows 10/11 блокирует на уровне ядра прямой доступ user-mode приложений к Bluetooth Classic L2CAP (`PSM 0x1001`). Вся логика протокола AAP изолирована за интерфейсом `IAapTransport` — приложение полноценно работает на Уровне 1 (BLE + Core Audio) без драйверов, а функции Уровня 2 (режимы прослушивания, жесты, автопауза при снятии наушника) временно отключены в UI до подключения моста AAP.

---

## Сборка из исходников

Требуется **Windows 10 (2004+) / Windows 11** и **.NET 8 SDK**.

```powershell
# Сборка и запуск всех unit-тестов
dotnet build EarLink.sln -c Release
dotnet test EarLink.sln -c Release

# Сборка одного портативного EarLink.exe (self-contained, без установки .NET)
dotnet publish src/EarLink.App/EarLink.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none -p:DebugSymbols=false `
  -o dist/EarLink-win-x64
```

---

## Отказ от ответственности и лицензия

Проект распространяется под лицензией **MIT** — см. [LICENSE](LICENSE).
EarLink является независимым open-source проектом и никак не аффилирован с Apple Inc. Apple и AirPods являются зарегистрированными товарными знаками Apple Inc. и упоминаются исключительно для обозначения совместимости. Вся реализация протоколов и векторная графика интерфейса написаны с нуля.

---

<div align="center">
  Made by <a href="https://github.com/GRAVES1TE">GRAVES1TE</a>
</div>
