// 关卡模组关卡清单读取
//
// 关卡模组被选择时，LevelMod 从 Levels 目录中读取可游玩的关卡并排序。
//
// 行为规格：
// - 只接受编号为 01 至 99 的 JSON 关卡文件，并保留两位编号作为关卡名称。
// - 忽略点开头文件。
// - 按关卡编号升序返回关卡，编号可以不连续。
// - 其他编号不合规的 JSON 文件使扫描抛出异常，异常消息包含问题文件名。

using OpenSolarMax.Game.Modding;
using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game.Tests;

public class LevelModLoadingTest
{
    private sealed class DescendingFileSystem : MemoryFileSystem
    {
        protected override IEnumerable<UPath> EnumeratePathsImpl(
            UPath path,
            string searchPattern,
            SearchOption searchOption,
            SearchTarget searchTarget
        ) =>
            base.EnumeratePathsImpl(path, searchPattern, searchOption, searchTarget)
                .OrderByDescending(entry => entry.FullName, StringComparer.Ordinal);
    }

    private static LevelModInfo CreateModInfo(IFileSystem fileSystem)
    {
        var root = fileSystem.GetDirectoryEntry("/");
        return new LevelModInfo(
            root,
            "TestLevels",
            "Test Levels",
            null,
            null,
            "tests",
            "1.0",
            "Level list fixture",
            "https://example.invalid",
            null,
            null,
            fileSystem.GetDirectoryEntry("/Levels"),
            new BackgroundScrolling(0, 0, new RelativeSpacing(null))
        );
    }

    [Fact]
    public void ReturnsValidLevelNumbersInNumericOrderAndIgnoresDotFiles()
    {
        // 数据准备阶段，使用按降序枚举的目录，写入不连续的关卡编号与点开头的 JSON 文件。
        using var fileSystem = new DescendingFileSystem();
        fileSystem.CreateDirectory("/Levels");
        foreach (
            var fileName in new[] { "10.json", "99.json", "03.json", "01.json", ".shared.json" }
        )
            fileSystem.WriteAllText("/Levels/" + fileName, "{}");

        // 执行被测功能，通过公开的 LevelMod.LoadFrom 获取关卡列表。
        var mod = LevelMod.LoadFrom(CreateModInfo(fileSystem));

        // 断言列表只包含合法的两位编号，并按编号升序排列。
        Assert.Equal(new[] { "01", "03", "10", "99" }, mod.Levels.Select(level => level.Name));
    }

    [Theory]
    [InlineData("00.json")]
    [InlineData("1.json")]
    [InlineData("100.json")]
    [InlineData("a1.json")]
    [InlineData("０1.json")]
    [InlineData("01.extra.json")]
    public void RejectsJsonFilesWithInvalidLevelNumbers(string fileName)
    {
        // 数据准备阶段，写入一个不符合两位数字编号规则的 JSON 文件名。
        using var fileSystem = new MemoryFileSystem();
        fileSystem.CreateDirectory("/Levels");
        fileSystem.WriteAllText("/Levels/" + fileName, "{}");

        // 执行被测功能，通过公开的 LevelMod.LoadFrom 扫描关卡模组文件。
        var action = () => LevelMod.LoadFrom(CreateModInfo(fileSystem));

        // 断言关卡扫描因文件名不合规而抛出异常。
        var exception = Assert.ThrowsAny<Exception>(action);
        // 断言异常消息包含问题文件名。
        Assert.Contains(fileName, exception.Message, StringComparison.Ordinal);
    }
}
