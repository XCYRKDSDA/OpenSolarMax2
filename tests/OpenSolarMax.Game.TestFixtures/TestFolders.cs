using OpenSolarMax.Game;
using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game.TestFixtures;

/// <summary>
/// <see cref="IFolders"/> 的测试实现，用户配置、内容、行为模组、内容模组、关卡模组五类目录由测试直接给定。
/// </summary>
public sealed class TestFolders(
    IFileSystem userConfig,
    IFileSystem content,
    IFileSystem behaviorMods,
    IFileSystem contentMods,
    IFileSystem levelMods
) : IFolders
{
    public IFileSystem UserData { get; } = new MemoryFileSystem();

    public IFileSystem UserConfig { get; } = userConfig;

    public IFileSystem Content { get; } = content;

    public IFileSystem BehaviorMods { get; } = behaviorMods;

    public IFileSystem ContentMods { get; } = contentMods;

    public IFileSystem LevelMods { get; } = levelMods;
}
