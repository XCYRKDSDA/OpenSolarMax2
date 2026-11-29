using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 强制进程采用 Mesa llvmpipe 软件光栅化器，保证 CI 无 GPU 也可运行且像素结果逐字节确定。
/// 须在创建任何 GraphicsDevice 之前调用；图形设备夹具在创建设备前调用本方法。
/// </summary>
public static class SoftwareRendering
{
    [DllImport("libc", CharSet = CharSet.Ansi)]
    private static extern int setenv(string name, string value, int overwrite);

    /// <summary>
    /// 写入软件渲染环境变量。可在设备创建前重复调用。
    /// </summary>
    public static void Force()
    {
        // 进程存在两层互不同步的环境：.NET 启动时把原生环境快照进托管环境表，
        // 此后托管接口只读写托管表，libc setenv 只读写 C 环境，双向都不同步。
        // Mesa 与 libglvnd 通过 getenv 读取 C 环境，而托管设置进不了 C 环境，
        // 故必须用 libc setenv 写入 C 环境才能切换到 llvmpipe 软件光栅化器。
        setenv("__GLX_VENDOR_LIBRARY_NAME", "mesa", 1);
        setenv("LIBGL_ALWAYS_SOFTWARE", "1", 1);
        // 反之 native setenv 的修改托管侧读取不到，
        // 故再经托管接口设置一遍，使 Environment.GetEnvironmentVariable 等托管读取与「已设置」保持一致。
        Environment.SetEnvironmentVariable("__GLX_VENDOR_LIBRARY_NAME", "mesa");
        Environment.SetEnvironmentVariable("LIBGL_ALWAYS_SOFTWARE", "1");
    }

    [ModuleInitializer]
    internal static void Initialize() => Force();
}
