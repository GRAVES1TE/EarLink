using System.Runtime.InteropServices;
using EarLink.Audio.Interop;

namespace EarLink.Audio;

/// <summary>
/// Нативное подключение / отключение спаренных Bluetooth A2DP-наушников в Windows 10/11
/// через драйвер BthA2dp.sys (KSPROPSETID_BtAudio / KSPROPERTY_ONESHOT_RECONNECT).
/// Работает без прав администратора и без открытия окна «Параметры Windows».
/// </summary>
public static class BluetoothAudioConnector
{
    private static readonly Guid IidDeviceTopology = new("2A07407E-6497-4A18-9787-32F79BD0D98F");
    private static readonly Guid IidKsControl = new("28F54685-06FD-11D2-B27A-00A0C9223196");
    private static readonly Guid KsPropSetIdBtAudio = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");

    private const uint KsPropertyOneshotReconnect = 0;
    private const uint KsPropertyOneshotDisconnect = 1;
    private const uint KsPropertyTypeGet = 0x00000001;
    private const uint ClsCtxAll = 23;

    public static bool TryReconnect(string deviceNameContains) =>
        SendBtAudioProperty(deviceNameContains, KsPropertyOneshotReconnect);

    public static bool TryDisconnect(string deviceNameContains) =>
        SendBtAudioProperty(deviceNameContains, KsPropertyOneshotDisconnect);

    private static bool SendBtAudioProperty(string deviceNameContains, uint propertyId)
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
        try
        {
            // Ищем и среди активных, и среди отключённых (Unplugged) Bluetooth-аудиоустройств.
            if (enumerator.EnumAudioEndpoints(EDataFlow.eRender, DeviceStateFlags.Active | DeviceStateFlags.Unplugged, out var collection) != 0
                || collection is null)
            {
                return false;
            }

            try
            {
                collection.GetCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    if (collection.Item(i, out var endpoint) != 0 || endpoint is null)
                        continue;

                    try
                    {
                        string name = GetFriendlyName(endpoint);
                        if (!name.Contains(deviceNameContains, StringComparison.OrdinalIgnoreCase)
                            || CoreAudioController.LooksLikeHandsFree(name))
                        {
                            continue;
                        }

                        if (InvokeKsPropertyOnEndpoint(enumerator, endpoint, propertyId))
                            return true;
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(endpoint);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(collection);
            }

            return false;
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    private static bool InvokeKsPropertyOnEndpoint(IMMDeviceEnumerator enumerator, IMMDevice endpoint, uint propertyId)
    {
        var iidTopo = IidDeviceTopology;
        if (endpoint.Activate(ref iidTopo, ClsCtxAll, 0, out var topoObj) != 0 || topoObj is not IDeviceTopology endpointTopo)
            return false;

        try
        {
            if (endpointTopo.GetConnector(0, out var connector) != 0 || connector is null)
                return false;

            try
            {
                if (connector.GetDeviceIdConnectedTo(out string connectedDeviceId) != 0 || string.IsNullOrWhiteSpace(connectedDeviceId))
                    return false;

                if (enumerator.GetDevice(connectedDeviceId, out var adapterDevice) != 0 || adapterDevice is null)
                    return false;

                try
                {
                    var iidKs = IidKsControl;
                    if (adapterDevice.Activate(ref iidKs, ClsCtxAll, 0, out var ksObj) != 0 || ksObj is not IKsControl ksControl)
                        return false;

                    try
                    {
                        var prop = new KsProperty
                        {
                            Set = KsPropSetIdBtAudio,
                            Id = propertyId,
                            Flags = KsPropertyTypeGet
                        };

                        int hr = ksControl.KsProperty(ref prop, (uint)Marshal.SizeOf<KsProperty>(), 0, 0, out _);
                        return hr == 0;
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(ksControl);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(adapterDevice);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(connector);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(endpointTopo);
        }
    }

    private static string GetFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0 || store is null)
            return string.Empty;

        try
        {
            var key = PropertyKey.PkeyDeviceFriendlyName;
            if (store.GetValue(ref key, out var pv) == 0)
            {
                try
                {
                    return pv.GetString() ?? string.Empty;
                }
                finally
                {
                    Ole32.PropVariantClear(ref pv);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }

        return string.Empty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KsProperty
    {
        public Guid Set;
        public uint Id;
        public uint Flags;
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceTopology
    {
        [PreserveSig] int GetConnectorCount(out uint pCount);
        [PreserveSig] int GetConnector(uint nIndex, out IConnector ppConnector);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IConnector
    {
        [PreserveSig] int GetType(out int pType);
        [PreserveSig] int GetDataFlow(out int pFlow);
        [PreserveSig] int ConnectTo(IConnector pConnectTo);
        [PreserveSig] int Disconnect();
        [PreserveSig] int IsConnected(out bool pbConnected);
        [PreserveSig] int GetConnectedTo(out IConnector ppConTo);
        [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string ppwstrConnectorId);
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string ppwstrDeviceId);
    }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IKsControl
    {
        [PreserveSig]
        int KsProperty(
            ref KsProperty property,
            uint propertyLength,
            nint propertyData,
            uint dataLength,
            out uint bytesReturned);
    }
}
