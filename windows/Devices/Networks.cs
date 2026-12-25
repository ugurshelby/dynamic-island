using System.Runtime.InteropServices;

namespace Isoletta;

internal static partial class Networks
{
    internal record Profile(Guid Adapter,string Name,string Ssid,bool Open);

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

    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern uint WlanGetProfile(IntPtr handle,ref Guid adapter,string name,IntPtr reserved,
        out IntPtr xml,IntPtr flags,IntPtr access);

    // A profile can carry any name. Only its settings say which network it joins.
    // Windows returns them without the password unless it is asked for, and Isoletta never asks.
    static Profile Describe(IntPtr handle,Guid adapter,string name)
    {
        if (WlanGetProfile(handle,ref adapter,name,0,out var text,0,0)!=0) return new(adapter,name,name,false);
        try { return ParseProfile(adapter,name,Marshal.PtrToStringUni(text)??""); }
        finally { WlanFreeMemory(text); }
    }

    internal static Profile ParseProfile(Guid adapter,string name,string xml)
    {
        try
        {
            var root=System.Xml.Linq.XElement.Parse(xml);
            string? Value(string parent,string child)=>root.Descendants().FirstOrDefault(e=>e.Name.LocalName==parent)?
                .Elements().FirstOrDefault(e=>e.Name.LocalName==child)?.Value;
            return new(adapter,name,Value("SSID","name")??Decode(Value("SSID","hex"))??name,Value("authEncryption","authentication") is "open" or "OWE" && Value("authEncryption","encryption") is "none" or "AES");
        }
        catch (System.Xml.XmlException) { return new(adapter,name,name,false); }
    }

    static string? Decode(string? hex)
    {
        try { return string.IsNullOrEmpty(hex) ? null : System.Text.Encoding.UTF8.GetString(Convert.FromHexString(hex)); }
        catch (FormatException) { return null; }
    }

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
                            if (!string.IsNullOrWhiteSpace(name)) result.Add(Describe(handle,adapter,name));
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
