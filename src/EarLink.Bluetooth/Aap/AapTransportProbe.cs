using System.Runtime.InteropServices;
using System.Text;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;

namespace EarLink.Bluetooth.Aap;

public sealed record AapProbeReport(
    string DeviceName,
    string ClassicMac,
    bool IsConnected,
    IReadOnlyList<string> DiscoveredRfcommServices,
    bool WinRtAapRfcommOpened,
    string WinRtDetail,
    bool WinSockL2CapOpened,
    string WinSockDetail,
    byte[]? HandshakeResponse);

/// <summary>
/// Живой диагностический зонд для проверки доступности AAP (L2CAP 0x1001 / RFCOMM UUID 74ec2172-...)
/// на реальных AirPods Pro 2 под Windows 10/11 без драйверов.
/// </summary>
public static class AapTransportProbe
{
    private const int AfBth = 32;
    private const int SockStream = 1;
    private const int SockSeqPacket = 5;
    private const int BthProtoRfcomm = 3;
    private const int BthProtoL2Cap = 0x0100;

    public static async Task<AapProbeReport> ProbeAsync(ulong classicBluetoothAddress, CancellationToken cancellationToken = default)
    {
        var servicesList = new List<string>();
        string deviceName = "Unknown";
        bool isConnected = false;
        bool winRtOpened = false;
        string winRtDetail = "Не проверялось";
        byte[]? handshakeResponse = null;

        try
        {
            using var device = await BluetoothDevice.FromBluetoothAddressAsync(classicBluetoothAddress);
            if (device is null)
            {
                winRtDetail = "BluetoothDevice.FromBluetoothAddressAsync вернул null (устройство не спарено?).";
            }
            else
            {
                deviceName = device.Name;
                isConnected = device.ConnectionStatus == BluetoothConnectionStatus.Connected;

                var rfcommResult = await device.GetRfcommServicesAsync(BluetoothCacheMode.Uncached);
                foreach (var svc in rfcommResult.Services)
                {
                    servicesList.Add($"{svc.ServiceId.Uuid} ({svc.ConnectionServiceName})");
                }

                var aapService = rfcommResult.Services
                    .FirstOrDefault(s => s.ServiceId.Uuid == AapPacketCodec.AapServiceUuid);

                if (aapService is null)
                {
                    winRtDetail = $"AAP UUID ({AapPacketCodec.AapServiceUuid}) не найден среди {rfcommResult.Services.Count} RFCOMM-сервисов (status={rfcommResult.Error}).";
                }
                else
                {
                    try
                    {
                        using var socket = new StreamSocket();
                        await socket.ConnectAsync(
                            aapService.ConnectionHostName,
                            aapService.ConnectionServiceName,
                            SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication);

                        winRtOpened = true;
                        winRtDetail = "StreamSocket к AAP UUID открыт! Отправляем Handshake...";

                        using var writer = new DataWriter(socket.OutputStream);
                        writer.WriteBytes(AapPacketCodec.BuildHandshake());
                        await writer.StoreAsync();

                        using var reader = new DataReader(socket.InputStream)
                        {
                            InputStreamOptions = InputStreamOptions.Partial
                        };
                        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        timeoutCts.CancelAfter(TimeSpan.FromSeconds(2));

                        var loaded = await reader.LoadAsync(256).AsTask(timeoutCts.Token);
                        if (loaded > 0)
                        {
                            handshakeResponse = new byte[loaded];
                            reader.ReadBytes(handshakeResponse);
                            winRtDetail = $"УСПЕХ: получено {loaded} байт ответа на Handshake!";
                        }
                        else
                        {
                            winRtDetail = "Сокет открылся, но ответ на Handshake не пришёл за 2с.";
                        }
                    }
                    catch (Exception ex)
                    {
                        winRtDetail = $"Ошибка подключения к AAP UUID: {ex.GetType().Name} (0x{ex.HResult:X8}): {ex.Message}";
                    }
                }
            }
        }
        catch (Exception ex)
        {
            winRtDetail = $"WinRT ошибка: {ex.GetType().Name}: {ex.Message}";
        }

        // Проверка 2: WinSock2 AF_BTH + BTHPROTO_L2CAP (PSM 0x1001)
        var (l2capOk, l2capDetail) = ProbeWinSockL2Cap(classicBluetoothAddress);

        return new AapProbeReport(
            DeviceName: deviceName,
            ClassicMac: Continuity.ContinuityPacketParser.FormatBluetoothAddress(classicBluetoothAddress),
            IsConnected: isConnected,
            DiscoveredRfcommServices: servicesList,
            WinRtAapRfcommOpened: winRtOpened,
            WinRtDetail: winRtDetail,
            WinSockL2CapOpened: l2capOk,
            WinSockDetail: l2capDetail,
            HandshakeResponse: handshakeResponse);
    }

    private static (bool Opened, string Detail) ProbeWinSockL2Cap(ulong btAddr)
    {
        var sb = new StringBuilder();
        var wsaData = new WSAData();
        int wsaInit = WSAStartup(0x0202, ref wsaData);
        if (wsaInit != 0)
            return (false, $"WSAStartup failed: {wsaInit}");

        try
        {
            foreach (var (sockTypeName, sockType) in new[] { ("SOCK_SEQPACKET", SockSeqPacket), ("SOCK_STREAM", SockStream) })
            {
                nint s = socket(AfBth, sockType, BthProtoL2Cap);
                if (s == -1)
                {
                    int err = WSAGetLastError();
                    sb.Append($"{sockTypeName}+L2CAP socket() failed WSA={err}; ");
                    continue;
                }

                try
                {
                    var addr = new SOCKADDR_BTH
                    {
                        addressFamily = (ushort)AfBth,
                        btAddr = btAddr,
                        serviceClassId = Guid.Empty,
                        port = AapPacketCodec.L2CapPsm
                    };

                    int res = connect(s, ref addr, Marshal.SizeOf<SOCKADDR_BTH>());
                    if (res == 0)
                    {
                        return (true, $"{sockTypeName}+L2CAP connect(PSM 0x1001) SUCCEEDED!");
                    }

                    int err = WSAGetLastError();
                    sb.Append($"{sockTypeName}+L2CAP connect() failed WSA={err}; ");
                }
                finally
                {
                    closesocket(s);
                }
            }

            return (false, sb.ToString().Trim());
        }
        finally
        {
            WSACleanup();
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SOCKADDR_BTH
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WSAData
    {
        public ushort wVersion;
        public ushort wHighVersion;
        public ushort iMaxSockets;
        public ushort iMaxUdpDg;
        public nint lpVendorInfo;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string szDescription;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
        public string szSystemStatus;
    }

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int WSAStartup(ushort wVersionRequested, ref WSAData lpWSAData);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int WSACleanup();

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern nint socket(int af, int type, int protocol);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int connect(nint s, ref SOCKADDR_BTH name, int namelen);

    [DllImport("ws2_32.dll", SetLastError = true)]
    private static extern int closesocket(nint s);

    [DllImport("ws2_32.dll")]
    private static extern int WSAGetLastError();
}
