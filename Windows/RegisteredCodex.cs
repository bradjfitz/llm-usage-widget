using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ChatGPTUsage.Windows;

internal static class RegisteredCodex
{
    private const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    private const int BufferRequired = 122;

    // Package registration is readable even when the WindowsApps directory cannot be listed.
    internal static string? Find()
    {
        uint count = 0, length = 0;
        if (GetPackagesByPackageFamily(Family, ref count, null, ref length, IntPtr.Zero) != BufferRequired)
            return null;

        var names = new IntPtr[count];
        var buffer = Marshal.AllocHGlobal(checked((int)length * sizeof(char)));
        try
        {
            if (GetPackagesByPackageFamily(Family, ref count, names, ref length, buffer) != 0)
                return null;
            foreach (var pointer in names.Take((int)count))
            {
                var name = Marshal.PtrToStringUni(pointer);
                if (name is null) continue;
                uint size = 0;
                if (GetPackagePathByFullName(name, ref size, null) != BufferRequired) continue;
                var path = new StringBuilder(checked((int)size));
                if (GetPackagePathByFullName(name, ref size, path) != 0) continue;
                var executable = Path.Combine(path.ToString(), "app", "resources", "codex.exe");
                if (File.Exists(executable)) return executable;
            }
            return null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count,
        [Out] IntPtr[]? names, ref uint length, IntPtr buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder? path);
}
