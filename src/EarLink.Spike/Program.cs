using EarLink.Audio;
using EarLink.Bluetooth;
using EarLink.Bluetooth.Aap;
using EarLink.Bluetooth.Continuity;
using EarLink.Bluetooth.Irk;
using EarLink.Core.Models;

Console.OutputEncoding = System.Text.Encoding.UTF8;

string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
int durationSec = args.Length > 1 && int.TryParse(args[1], out var sec) ? sec : 15;

switch (mode)
{
    case "ble":
        await RunBleSpikeAsync(durationSec);
        break;
    case "irk":
        RunIrkSpike(args.Length > 1 ? args[1] : null);
        break;
    case "aap":
        string mac = args.Length > 1 ? args[1] : "40:B3:FA:6A:00:AA";
        await RunAapSpikeAsync(mac);
        break;
    case "audio":
        RunAudioSpike();
        break;
    case "diag":
        await RunDiagSpikeAsync();
        break;
    case "autopause":
        await RunAutoPauseSpikeAsync(durationSec);
        break;
    default:
        Console.WriteLine("EarLink.Spike — живая диагностика железа Windows 10/11");
        Console.WriteLine("Использование:");
        Console.WriteLine("  ble [сек]        — слушать Apple Continuity BLE пакеты (по умолчанию 15с)");
        Console.WriteLine("  irk [MAC]        — проверить чтение IRK из реестра Windows BTHPORT");
        Console.WriteLine("  aap [MAC]        — проверить доступность AAP (WinRT RFCOMM + WinSock L2CAP 0x1001)");
        Console.WriteLine("  audio            — вывести активные Core Audio выходы/микрофоны и HFP-флаги");
        break;
}

static async Task RunBleSpikeAsync(int seconds)
{
    Console.WriteLine($"[BLE] Запуск сканирования Apple Continuity (0x004C / 0x07) на {seconds} сек...");
    Console.WriteLine("[BLE] Открой кейс или достань наушник, чтобы увидеть живые пакеты.");

    await using var watcher = new BleContinuityWatcher(minRssiFallback: -95);
    int count = 0;

    watcher.SnapshotReceived += (_, snap) =>
    {
        count++;
        string rawHex = Convert.ToHexString(snap.RawPayload);
        string fmtBat(BatteryReading r) => r.IsAvailable ? $"{r.Percent}%{(r.IsCharging ? "+" : "")}" : "--";

        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss.fff}] #{count} {snap.Model} | Addr={snap.BleAddressFormatted} | RSSI={snap.Rssi} dBm | " +
            $"L={fmtBat(snap.Battery.Left)} R={fmtBat(snap.Battery.Right)} Case={fmtBat(snap.Battery.Case)} | " +
            $"InEar(L={snap.EarDetection.LeftInEar},R={snap.EarDetection.RightInEar}) | " +
            $"Lid={(snap.IsLidOpen ? "OPEN" : "CLOSED")}#{snap.LidOpenCounter} | IRK={snap.IsIrkMatched}");
        Console.WriteLine($"    HEX: {rawHex}");
    };

    watcher.Start();
    await Task.Delay(TimeSpan.FromSeconds(seconds));
    watcher.Stop();

    Console.WriteLine($"[BLE] Завершено. Поймано пакетов: {count}");
}

static void RunIrkSpike(string? targetMac)
{
    Console.WriteLine($"[IRK] Проверка реестра BTHPORT\\Parameters\\Keys (target={targetMac ?? "любой"})...");
    var res = RegistryIrkExtractor.TryExtract(targetMac);
    Console.WriteLine($"  Success:           {res.Success}");
    Console.WriteLine($"  RequiresElevation: {res.RequiresElevation}");
    Console.WriteLine($"  AdapterMac:        {res.AdapterMac ?? "-"}");
    Console.WriteLine($"  DeviceMac:         {res.DeviceMac ?? "-"}");
    Console.WriteLine($"  Message:           {res.Message}");
    if (res.IrkBytes is not null)
    {
        Console.WriteLine($"  IRK (hex):         {Convert.ToHexString(res.IrkBytes)}");
    }
}

static async Task RunAapSpikeAsync(string mac)
{
    ulong btAddr = ParseMac(mac);
    Console.WriteLine($"[AAP] Диагностика транспорта для {mac} (0x{btAddr:X12})...");
    var report = await AapTransportProbe.ProbeAsync(btAddr);

    Console.WriteLine($"  DeviceName:         {report.DeviceName}");
    Console.WriteLine($"  ClassicMac:         {report.ClassicMac}");
    Console.WriteLine($"  IsConnected:        {report.IsConnected}");
    Console.WriteLine($"  RFCOMM services ({report.DiscoveredRfcommServices.Count}):");
    foreach (var s in report.DiscoveredRfcommServices)
        Console.WriteLine($"    - {s}");
    Console.WriteLine($"  WinRT AAP Opened:   {report.WinRtAapRfcommOpened}");
    Console.WriteLine($"  WinRT Detail:       {report.WinRtDetail}");
    Console.WriteLine($"  WinSock L2CAP Open: {report.WinSockL2CapOpened}");
    Console.WriteLine($"  WinSock Detail:     {report.WinSockDetail}");
    if (report.HandshakeResponse is not null)
        Console.WriteLine($"  Handshake Resp:     {Convert.ToHexString(report.HandshakeResponse)}");
}

static void RunAudioSpike()
{
    Console.WriteLine("[AUDIO] Активные устройства Core Audio:");
    using var audio = new CoreAudioController();

    Console.WriteLine("  --- Render (Вывод) ---");
    foreach (var ep in audio.GetRenderEndpoints())
        Console.WriteLine($"    {(ep.IsDefault ? "*" : " ")} {ep.FriendlyName} [HFP={ep.IsHandsFree}] ({ep.Id})");

    Console.WriteLine("  --- Capture (Микрофоны) ---");
    foreach (var ep in audio.GetCaptureEndpoints())
        Console.WriteLine($"    {(ep.IsDefault ? "*" : " ")} {ep.FriendlyName} [HFP={ep.IsHandsFree}] ({ep.Id})");
}

static async Task RunDiagSpikeAsync()
{
    Console.WriteLine("=== DIAG 1: Windows SMTC Media Sessions ===");
    try
    {
        var mgr = await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var sessions = mgr.GetSessions();
        Console.WriteLine($"  Total SMTC sessions: {sessions.Count}");
        foreach (var s in sessions)
        {
            var pb = s.GetPlaybackInfo();
            Console.WriteLine($"  - App={s.SourceAppUserModelId} | Status={pb?.PlaybackStatus} | CanPause={pb?.Controls?.IsPauseEnabled}");
        }
        var cur = mgr.GetCurrentSession();
        Console.WriteLine($"  CurrentSession: {cur?.SourceAppUserModelId ?? "NULL"}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  SMTC ERROR: {ex}");
    }

    Console.WriteLine("\n=== DIAG 2: Core Audio Switch Test ===");
    using var audio = new CoreAudioController();
    var renders = audio.GetRenderEndpoints();
    var airpods = renders.FirstOrDefault(r => r.FriendlyName.Contains("AirPods", StringComparison.OrdinalIgnoreCase) && !r.IsHandsFree);
    Console.WriteLine($"  AirPods endpoint found: {airpods is not null} ({airpods?.FriendlyName})");
    if (airpods is not null)
    {
        bool ok = audio.SetDefaultRenderEndpoint(airpods.Id);
        Console.WriteLine($"  SetDefaultRenderEndpoint(AirPods) returned: {ok}");
        var after = audio.GetRenderEndpoints().FirstOrDefault(r => r.IsDefault);
        Console.WriteLine($"  Default render AFTER switch: {after?.FriendlyName}");
    }
}

static async Task RunAutoPauseSpikeAsync(int seconds)
{
    Console.WriteLine($"[AUTOPAUSE] Слушаю BLE + SMTC {seconds} сек. Включи музыку и вытащи ОДИН наушник из уха!");
    var autoPause = new MediaAutoPauseService { IsEnabled = true };
    await autoPause.InitializeAsync();

    await using var watcher = new BleContinuityWatcher(minRssiFallback: -95);
    byte? lastStatus = null;

    watcher.SnapshotReceived += async (_, snap) =>
    {
        byte statusByte = snap.RawPayload.Length > 5 ? snap.RawPayload[5] : (byte)0;
        var action = await autoPause.HandleEarStateAsync(snap.EarDetection);

        if (lastStatus != statusByte || action != MediaAction.None)
        {
            lastStatus = statusByte;
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss.fff}] Status=0x{statusByte:X2} (bin={Convert.ToString(statusByte, 2).PadLeft(8, '0')}) | " +
                $"InEar(L={snap.EarDetection.LeftInEar}, R={snap.EarDetection.RightInEar}) | " +
                $"InCase(L={snap.EarDetection.LeftInCase}, R={snap.EarDetection.RightInCase}) | " +
                $"Action={action} | HEX={Convert.ToHexString(snap.RawPayload[..Math.Min(12, snap.RawPayload.Length)])}");
        }
    };

    watcher.Start();
    await Task.Delay(TimeSpan.FromSeconds(seconds));
    watcher.Stop();
    Console.WriteLine("[AUTOPAUSE] Тест завершён.");
}

static ulong ParseMac(string mac)
{
    var clean = mac.Replace(":", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
    return Convert.ToUInt64(clean, 16);
}
