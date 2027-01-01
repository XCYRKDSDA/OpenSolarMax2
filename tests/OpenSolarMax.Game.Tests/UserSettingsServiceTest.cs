// 用户设置服务
//
// UserSettingsService 把窗口尺寸、全屏状态、显示器序号、音效音量、音乐音量、UI 尺寸档位七项设置
// 保存在用户配置目录下的单个 JSON 文件中。构造时读取文件，任一项设置被赋新值时把七项设置的全部当前值写回文件。
//
// 行为规格：
// - 文件不存在时，七项设置全部取默认值：窗口 1920×1080、不全屏、显示器序号为空、两种音量均为 100、UI 尺寸档位为 Medium。
// - 文件能解析为 JSON 对象时逐项读取，某一项缺失、类型不符或取值非法时只有这一项取默认值，规格之外的字段被忽略。
// - 窗口宽度小于 960 或窗口高度小于 540 时，该项取默认值，宽和高分别判定。
// - 显示器序号为负数时取默认值。
// - 音量超出 0 到 100 或不是整数时取默认值。
// - UI 尺寸档位取值为 Small、Medium、Large 之一，比较时不区分大小写，其他取值取默认值。
// - 文件不是合法 JSON 或顶层不是 JSON 对象时，七项设置全部取默认值。
// - 任一项设置被赋新值时立即把七项设置的全部当前值写入文件；赋的值与当前值相同时不写文件。
// - 保存后的文件能被重新读取：以同一配置目录再创建一个服务，读到的七项设置与保存前一致。

using OpenSolarMax.Game.TestFixtures;
using OpenSolarMax.Game.UserData;
using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game.Tests;

public class UserSettingsServiceTest : IDisposable
{
    /// <summary>
    /// 一项读取用例的输入：配置目录中 user-settings.json 的内容，为空表示该文件不存在。
    /// </summary>
    public sealed record ReadingCase(string? FileContent)
    {
        public static readonly ReadingCase FileMissing = new((string?)null);

        public static readonly ReadingCase EmptyObject = new("{}");
    }

    /// <summary>
    /// 一项读取用例的期望结果：构造服务后读到的七项设置。
    /// </summary>
    public sealed record ReadingExpectation(
        int WindowWidth,
        int WindowHeight,
        bool IsFullScreen,
        int? DisplayIndex,
        int SfxVolume,
        int MusicVolume,
        UiScaleSize UiScale
    )
    {
        public static readonly ReadingExpectation Defaults = new(
            1920,
            1080,
            false,
            null,
            100,
            100,
            UiScaleSize.Medium
        );
    }

    public static IEnumerable<object[]> ReadingCases()
    {
        const string customized =
            /*lang=json,strict*/
            """
                {
                  "WindowWidth": 1280,
                  "WindowHeight": 720,
                  "IsFullScreen": true,
                  "DisplayIndex": 2,
                  "SfxVolume": 30,
                  "MusicVolume": 0,
                  "UiScale": "Large"
                }
                """;

        yield return [ReadingCase.FileMissing, ReadingExpectation.Defaults];

        yield return [ReadingCase.EmptyObject, ReadingExpectation.Defaults];

        yield return
        [
            new ReadingCase(customized),
            new ReadingExpectation(1280, 720, true, 2, 30, 0, UiScaleSize.Large),
        ];

        yield return
        [
            new ReadingCase("""{"WindowWidth": 1280, "MusicVolume": 20}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 20, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"WindowWidth": 959, "WindowHeight": 720}"""),
            new ReadingExpectation(1920, 720, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"WindowWidth": 1280, "WindowHeight": 539}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"DisplayIndex": -1, "WindowWidth": 1280}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase(
                """{"DisplayIndex": "1", "IsFullScreen": 1, "UiScale": 2, "SfxVolume": "30", "MusicVolume": 20}"""
            ),
            new ReadingExpectation(1920, 1080, false, null, 100, 20, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"DisplayIndex": 0}"""),
            new ReadingExpectation(1920, 1080, false, 0, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase(
                """{"WindowWidth": 960, "WindowHeight": 540, "SfxVolume": 0, "MusicVolume": 100}"""
            ),
            new ReadingExpectation(960, 540, false, null, 0, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"SfxVolume": 101, "MusicVolume": -1, "WindowWidth": 1280}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"SfxVolume": 50.5, "MusicVolume": 20, "WindowWidth": 1280}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 20, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"UiScale": "Huge", "WindowWidth": 1280}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"UiScale": "0"}"""),
            new ReadingExpectation(1920, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"UiScale": "small"}"""),
            new ReadingExpectation(1920, 1080, false, null, 100, 100, UiScaleSize.Small),
        ];

        yield return
        [
            new ReadingCase(
                """{"IsFullScreen": "yes", "WindowWidth": "1280", "MusicVolume": 20}"""
            ),
            new ReadingExpectation(1920, 1080, false, null, 100, 20, UiScaleSize.Medium),
        ];

        yield return
        [
            new ReadingCase("""{"SomethingElse": 1, "WindowWidth": 1280}"""),
            new ReadingExpectation(1280, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return [new ReadingCase("""{"WindowWidth": 1280,"""), ReadingExpectation.Defaults];

        yield return [new ReadingCase("""[1, 2, 3]"""), ReadingExpectation.Defaults];
    }

    /// <summary>
    /// 测试使用的配置目录，位于输出目录的 TestData 下。保存设置依赖操作系统的改名操作，
    /// 所以配置目录使用物理文件系统，而不是内存文件系统。
    /// </summary>
    private readonly string _configDirectory = Path.Combine(
        AppContext.BaseDirectory,
        "TestData",
        nameof(UserSettingsServiceTest),
        Guid.NewGuid().ToString("N")
    );

    /// <summary>
    /// 把文件内容写入配置目录；文件内容为空时不创建文件。
    /// </summary>
    private IFolders CreateFolders(string? fileContent)
    {
        Directory.CreateDirectory(_configDirectory);
        var fileSystem = new PhysicalFileSystem();
        if (fileContent is not null)
            File.WriteAllText(Path.Combine(_configDirectory, "user-settings.json"), fileContent);

        return new TestFolders(
            fileSystem.GetOrCreateSubFileSystem(
                fileSystem.ConvertPathFromInternal(_configDirectory)
            ),
            new MemoryFileSystem(),
            new MemoryFileSystem(),
            new MemoryFileSystem(),
            new MemoryFileSystem()
        );
    }

    public void Dispose()
    {
        if (Directory.Exists(_configDirectory))
            Directory.Delete(_configDirectory, true);
    }

    /// <summary>
    /// 七项保存用例：每一项用例只把一项设置改为非默认值，并给出此时重新读取到的七项设置。
    /// </summary>
    public static IEnumerable<object[]> SavingCases()
    {
        yield return
        [
            new Action<IUserSettingsService>(service => service.WindowWidth = 1600),
            new ReadingExpectation(1600, 1080, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.WindowHeight = 900),
            new ReadingExpectation(1920, 900, false, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.IsFullScreen = true),
            new ReadingExpectation(1920, 1080, true, null, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.DisplayIndex = 2),
            new ReadingExpectation(1920, 1080, false, 2, 100, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.SfxVolume = 30),
            new ReadingExpectation(1920, 1080, false, null, 30, 100, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.MusicVolume = 0),
            new ReadingExpectation(1920, 1080, false, null, 100, 0, UiScaleSize.Medium),
        ];

        yield return
        [
            new Action<IUserSettingsService>(service => service.UiScale = UiScaleSize.Small),
            new ReadingExpectation(1920, 1080, false, null, 100, 100, UiScaleSize.Small),
        ];
    }

    /// <summary>
    /// 读取服务当前的七项设置，组成便于整体比较的期望结构。
    /// </summary>
    private static ReadingExpectation Current(IUserSettingsService service) =>
        new(
            service.WindowWidth,
            service.WindowHeight,
            service.IsFullScreen,
            service.DisplayIndex,
            service.SfxVolume,
            service.MusicVolume,
            service.UiScale
        );

    [Theory]
    [MemberData(nameof(ReadingCases))]
    public void 构造时读取文件并按各项取值得到设置(
        ReadingCase readingCase,
        ReadingExpectation expected
    )
    {
        // 数据准备阶段，把用例的文件内容写入配置目录。
        var folders = CreateFolders(readingCase.FileContent);

        // 被测功能的执行方式，以该配置目录构造用户设置服务。
        var service = new UserSettingsService(folders);

        // 断言读到的七项设置与期望一致。
        Assert.Equal(expected, Current(service));
    }

    [Theory]
    [MemberData(nameof(SavingCases))]
    public void 修改任一项设置后立即保存全部设置(
        Action<IUserSettingsService> assign,
        ReadingExpectation expected
    )
    {
        // 数据准备阶段，使用没有设置文件的配置目录构造服务。
        var folders = CreateFolders(null);
        var service = new UserSettingsService(folders);

        // 被测功能的执行方式，只修改一项设置。
        assign(service);

        // 断言以同一配置目录重新构造的服务读到的七项设置与期望一致：修改的一项为修改值，其余六项为默认值。
        Assert.Equal(expected, Current(new UserSettingsService(folders)));
    }

    [Fact]
    public void 修改一项设置后其余非默认设置保持不变()
    {
        // 数据准备阶段，配置目录中的设置文件含有多项非默认值。
        var folders = CreateFolders(
            """{"WindowWidth": 1280, "IsFullScreen": true, "DisplayIndex": 1, "SfxVolume": 40, "UiScale": "Large"}"""
        );
        var service = new UserSettingsService(folders);

        // 被测功能的执行方式，只修改音乐音量。
        service.MusicVolume = 20;

        // 断言重新读取到的七项设置：音乐音量为修改值，文件中原有的五项非默认值保持不变，窗口高度为默认值。
        Assert.Equal(
            new ReadingExpectation(1280, 1080, true, 1, 40, 20, UiScaleSize.Large),
            Current(new UserSettingsService(folders))
        );
    }

    [Fact]
    public void 清空显示器序号后保存且重新读取时仍为空()
    {
        // 数据准备阶段，配置目录中的设置文件带有显示器序号 2。
        var folders = CreateFolders("""{"DisplayIndex": 2}""");
        var service = new UserSettingsService(folders);

        // 被测功能的执行方式，把显示器序号赋为空。
        service.DisplayIndex = null;

        // 断言重新读取到的显示器序号为空。
        Assert.Null(new UserSettingsService(folders).DisplayIndex);
    }

    [Fact]
    public void 赋的值与当前值相同时不写文件()
    {
        // 数据准备阶段，使用没有设置文件的配置目录构造服务。
        var folders = CreateFolders(null);
        var service = new UserSettingsService(folders);

        // 被测功能的执行方式，把七项设置各自赋为当前值。
        service.WindowWidth = 1920;
        service.WindowHeight = 1080;
        service.IsFullScreen = false;
        service.DisplayIndex = null;
        service.SfxVolume = 100;
        service.MusicVolume = 100;
        service.UiScale = UiScaleSize.Medium;

        // 断言配置目录中没有生成设置文件。
        Assert.False(File.Exists(Path.Combine(_configDirectory, "user-settings.json")));
    }

    [Fact]
    public void 赋的值与当前值相同时已有文件的内容不变()
    {
        // 数据准备阶段，配置目录中的设置文件写有音乐音量 20，排版与服务保存时的排版不同。
        var folders = CreateFolders("""{"MusicVolume":  20}""");
        var file = Path.Combine(_configDirectory, "user-settings.json");
        var contentBefore = File.ReadAllText(file);
        var service = new UserSettingsService(folders);

        // 被测功能的执行方式，把音乐音量赋为当前值 20。
        service.MusicVolume = 20;

        // 断言设置文件的内容与赋值之前相同。
        Assert.Equal(contentBefore, File.ReadAllText(file));
    }
}
