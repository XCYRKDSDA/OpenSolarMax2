using System.Runtime.InteropServices;

namespace OpenSolarMax.Game.Platform;

internal static class SdlWindow
{
    private static IEnumerable<string> LibraryNames()
    {
        if (OperatingSystem.IsWindows())
            yield return "SDL2.dll";
        else if (OperatingSystem.IsLinux())
            yield return "libSDL2-2.0.so.0";
        else if (OperatingSystem.IsMacOS())
        {
            yield return "libSDL2-2.0.0.dylib";
            yield return "libSDL2.dylib";
        }
    }

    // SDL 使用 Cdecl 调用约定，Windows x86 下也必须显式匹配。
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetWindowMinimumSizeDelegate(
        IntPtr window,
        int minimumWidth,
        int minimumHeight
    );

    private static SetWindowMinimumSizeDelegate Load()
    {
        foreach (var libraryName in LibraryNames())
        {
            if (!NativeLibrary.TryLoad(libraryName, out var handle))
                continue;

            var symbol = NativeLibrary.GetExport(handle, "SDL_SetWindowMinimumSize");
            return Marshal.GetDelegateForFunctionPointer<SetWindowMinimumSizeDelegate>(symbol);
        }

        throw new DllNotFoundException("无法加载 SDL2 原生库。");
    }

    private static readonly Lazy<SetWindowMinimumSizeDelegate> _setMinimumSize = new(Load);

    public static void SetMinimumSize(IntPtr window, int minimumWidth, int minimumHeight) =>
        _setMinimumSize.Value.Invoke(window, minimumWidth, minimumHeight);
}
