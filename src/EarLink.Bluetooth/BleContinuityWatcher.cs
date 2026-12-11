using EarLink.Bluetooth.Continuity;
using EarLink.Bluetooth.Irk;
using EarLink.Core.Contracts;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Storage.Streams;

namespace EarLink.Bluetooth;

/// <summary>
/// Монитор BLE-рекламы Apple Continuity на базе WinRT BluetoothLEAdvertisementWatcher.
/// </summary>
public sealed class BleContinuityWatcher : IBleMonitor
{
    private readonly BluetoothLEAdvertisementWatcher _watcher;
    private readonly short _minRssiFallback;
    private byte[]? _targetIrk;
    private bool _disposed;

    public event EventHandler<BleContinuitySnapshot>? SnapshotReceived;
    public bool IsRunning { get; private set; }

    public BleContinuityWatcher(short minRssiFallback = -78)
    {
        _minRssiFallback = minRssiFallback;
        _watcher = new BluetoothLEAdvertisementWatcher
        {
            ScanningMode = BluetoothLEScanningMode.Active
        };

        var appleFilter = new BluetoothLEManufacturerData
        {
            CompanyId = ContinuityPacketParser.AppleCompanyId
        };
        _watcher.AdvertisementFilter.Advertisement.ManufacturerData.Add(appleFilter);
        _watcher.Received += OnAdvertisementReceived;
        _watcher.Stopped += (_, _) => IsRunning = false;
    }

    public void SetTargetIrk(byte[]? irk16Bytes)
    {
        if (irk16Bytes is not null && irk16Bytes.Length != 16)
            throw new ArgumentException("IRK must be 16 bytes.", nameof(irk16Bytes));

        _targetIrk = irk16Bytes?.ToArray();
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
            return;

        _watcher.Start();
        IsRunning = true;
    }

    public void Stop()
    {
        if (!IsRunning)
            return;

        _watcher.Stop();
        IsRunning = false;
    }

    private void OnAdvertisementReceived(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
    {
        var irk = _targetIrk;
        bool isIrkMatched = false;

        if (irk is not null)
        {
            isIrkMatched = IrkRpaResolver.MatchesAnyByteOrder(args.BluetoothAddress, irk, out _);
            if (!isIrkMatched)
                return;
        }
        else if (args.RawSignalStrengthInDBm < _minRssiFallback)
        {
            return;
        }

        foreach (var mfg in args.Advertisement.ManufacturerData)
        {
            if (mfg.CompanyId != ContinuityPacketParser.AppleCompanyId)
                continue;

            var bytes = ReadBuffer(mfg.Data);
            if (ContinuityPacketParser.TryParse(args.BluetoothAddress, args.RawSignalStrengthInDBm, bytes, isIrkMatched, out var snapshot)
                && snapshot is not null)
            {
                SnapshotReceived?.Invoke(this, snapshot);
            }
        }
    }

    private static byte[] ReadBuffer(IBuffer buffer)
    {
        var data = new byte[buffer.Length];
        using var reader = DataReader.FromBuffer(buffer);
        reader.ReadBytes(data);
        return data;
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
            return ValueTask.CompletedTask;

        _disposed = true;
        Stop();
        _watcher.Received -= OnAdvertisementReceived;
        return ValueTask.CompletedTask;
    }
}
