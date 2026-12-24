using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using Microsoft.Win32.SafeHandles;
using Windows.Devices.Enumeration;

namespace Isoletta;

// Send a single reconnect/disconnect request to a paired audio endpoint.
// Do not disable services, unpair, or guess by display name.
internal static class BluetoothAudio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        void EnumAudioEndpoints();
        void GetDefaultAudioEndpoint();
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)] out object control);
    }
    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(ref Request request,uint length,IntPtr data,uint size,out uint returned);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Request { public Guid Set; public uint Id,Flags; }

    static bool SendTo(string deviceId,bool connect)
    {
        var devices=(IDevices)new Enumerator();
        IDevice? device=null;
        object? obj=null;
        try
        {
            devices.GetDevice(deviceId,out device);
            var iid=typeof(IKsControl).GUID;
            device.Activate(ref iid,23,0,out obj);
            var request=new Request{Set=new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"),Id=connect ? 0u : 1u,Flags=1};
            return ((IKsControl)obj).KsProperty(ref request,(uint)Marshal.SizeOf<Request>(),0,0,out _)>=0;
        }
        finally
        {
            if (obj!=null) Marshal.ReleaseComObject(obj);
            if (device!=null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(devices);
        }
    }

    public static bool Send(Guid container,bool connect)
    {
        if (container==Guid.Empty) return false;
        try
        {
            using var devices=new MMDeviceEnumerator();
            var key=new PropertyKey(new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),2);
            foreach (var endpoint in devices.EnumerateAudioEndPoints(DataFlow.Render,NAudio.CoreAudioApi.DeviceState.Active|NAudio.CoreAudioApi.DeviceState.Unplugged))
            using (endpoint)
            {
                try
                {
                    if (!endpoint.Properties.Contains(key) ||
                        !Guid.TryParse(endpoint.Properties[key].Value?.ToString(),out var id) || id!=container) continue;
                    var graph = endpoint.DeviceTopology;
                    for (uint i=0;i<graph.ConnectorCount;i++)
                        if (SendTo(graph.GetConnector(i).ConnectedToDeviceId,connect)) return true;
                }
                catch (Exception) { /* An endpoint can disappear during enumeration. */ }
            }
        }
        catch (Exception) { }
        return false;
    }

    [DllImport("BluetoothApis.dll",SetLastError=true)]
    static extern IntPtr BluetoothFindFirstRadio(ref uint size,out SafeFileHandle radio);
    [DllImport("BluetoothApis.dll")]
    static extern bool BluetoothFindRadioClose(IntPtr search);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool DeviceIoControl(SafeFileHandle h,uint code,ref ulong address,uint length,IntPtr output,uint outSize,out uint bytes,IntPtr overlapped);

    public static bool DisconnectAddress(string address)
    {
        string digits=address.Replace(":","").Replace("-","");
        if (digits.Length!=12 || !ulong.TryParse(digits,System.Globalization.NumberStyles.HexNumber,null,out ulong raw) || raw==0) return false;
        uint size=4;
        var search=BluetoothFindFirstRadio(ref size,out var radio);
        if (search==0) return false;
        try
        {
            using (radio) return DeviceIoControl(radio,0x41000C,ref raw,8,0,0,out _,0);
        }
        finally { BluetoothFindRadioClose(search); }
    }
}
