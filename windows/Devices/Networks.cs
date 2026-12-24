using System.Runtime.InteropServices;

namespace Isoletta;

internal static partial class Networks
{
    internal record Profile(Guid Adapter,string Name);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Connection
    {
        public int Mode;
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        public IntPtr Ssid, Bssids;
        public int Type;
        public uint Flags;
    }

    const string Dll="wlanapi.dll";
    [DllImport(Dll)] static extern uint WlanOpenHandle(uint version,IntPtr reserved,out uint negotiated,out IntPtr handle);
    [DllImport(Dll)] static extern uint WlanCloseHandle(IntPtr handle,IntPtr reserved);
    [DllImport(Dll)] static extern uint WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr list);
    [DllImport(Dll)] static extern uint WlanGetProfileList(IntPtr handle,ref Guid adapter,IntPtr reserved,out IntPtr profiles);
    [DllImport(Dll)] static extern void WlanFreeMemory(IntPtr memory);
    [DllImport(Dll)] static extern uint WlanDisconnect(IntPtr handle,ref Guid adapter,IntPtr reserved);
    [DllImport(Dll)] static extern uint WlanConnect(IntPtr handle,ref Guid adapter,ref Connection args,IntPtr reserved);
    [DllImport(Dll)] static extern uint WlanQueryInterface(IntPtr handle,ref Guid adapter,int opcode,IntPtr reserved,
        out uint size,out IntPtr data,IntPtr valueType);

    public static List<Profile> Profiles()
    {
        var result = new List<Profile>();
        if (WlanOpenHandle(2,0,out _,out var handle)!=0) return result;
        try
        {
            if (WlanEnumInterfaces(handle,0,out var list)!=0) return result;
            try
            {
                // Both native lists have two DWORDs followed by fixed-size entries.
                for (int i=0;i<Marshal.ReadInt32(list);i++)
                {
                    var adapter = Marshal.PtrToStructure<Guid>(list+8+i*(16+512+4));
                    if (WlanGetProfileList(handle,ref adapter,0,out var profiles)!=0) continue;
                    try
                    {
                        for (int j=0;j<Marshal.ReadInt32(profiles);j++)
                        {
                            var name=Marshal.PtrToStringUni(profiles+8+j*(512+4),256).Split('\0')[0];
                            if (!string.IsNullOrWhiteSpace(name)) result.Add(new(adapter,name));
                        }
                    }
                    finally { WlanFreeMemory(profiles); }
                }
            }
            finally { WlanFreeMemory(list); }
        }
        finally { WlanCloseHandle(handle,0); }
        return result;
    }

    public static bool Disconnect(Guid id,string name,CancellationToken token=default)
    {
        if (WlanOpenHandle(2,0,out _,out var handle)!=0) return false;
        try
        {
            if (WlanQueryInterface(handle,ref id,7,0,out var bytes,out var current,0)!=0) return false;
            try
            {
                if (bytes<556 || Marshal.ReadInt32(current)!=1) return false;
                int length=Marshal.ReadInt32(current,520);
                if (length is <1 or >32 || Marshal.PtrToStringUTF8(current+524,length)!=name) return false;
            }
            finally { WlanFreeMemory(current); }
            if (WlanDisconnect(handle,ref id,0)!=0) return false;
            for (int i=0;i<20;i++)
            {
                if (token.WaitHandle.WaitOne(200)) token.ThrowIfCancellationRequested();
                if (WlanQueryInterface(handle,ref id,6,0,out var size,out var state,0)!=0) continue;
                try { if (size>=4 && Marshal.ReadInt32(state)==4) return true; }
                finally { WlanFreeMemory(state); }
            }
            return false;
        }
        finally { WlanCloseHandle(handle,0); }
    }

    public static bool Connect(Profile target,CancellationToken token=default)
    {
        if (WlanOpenHandle(2,0,out _,out var handle)!=0) return false;
        try
        {
            var id = target.Adapter;
            var request = new Connection { Mode=0,Name=target.Name,Type=3 };
            if (WlanConnect(handle,ref id,ref request,0)!=0) return false;
            for (int attempt=0;attempt<24;attempt++)
            {
                if (token.WaitHandle.WaitOne(400)) token.ThrowIfCancellationRequested();
                if (WlanQueryInterface(handle,ref id,7,0,out var size,out var data,0)!=0) continue;
                try
                {
                    if (size>=520 && Marshal.ReadInt32(data)==1 &&
                        Marshal.PtrToStringUni(data+8,256).Split('\0')[0] == target.Name) return true;
                }
                finally { WlanFreeMemory(data); }
            }
            return false;
        }
        finally { WlanCloseHandle(handle,0); }
    }
}
