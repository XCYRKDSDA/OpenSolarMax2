// 关卡进入游玩阶段
//
// LevelSession 通过 ModSession.LoadLevel 创建。
// 加载过程保持 Loading，加载完成之后进入 Playing。
//
// - 加载过程中以及加载完成之后，LevelSession.World 中恰好存在一个 LevelLifecycleState。
// - 加载过程中每次执行模拟更新的情况下，该组件的 Phase 字段保持 Loading。
// - 加载完成之后，该组件的 Phase 字段等于 Playing。

using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Sessions;
using OpenSolarMax.Game.TestFixtures;
using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game.Tests;

/// <summary>
/// 记录测试行为模组在加载过程中观察到的关卡生命周期组件数量与阶段名称。
/// </summary>
public static class LifecycleProbeRecorder
{
    public static List<int> ObservedCounts { get; } = [];
    public static List<string> ObservedPhases { get; } = [];
}

public class LevelSessionPlayingPhaseTransitionTest(GraphicsDeviceFixture deviceFixture)
{
    private static void CompileBehaviorMod(string sourcePath, string assemblyPath)
    {
        var source = File.ReadAllText(sourcePath);
        var syntaxTree = CSharpSyntaxTree.ParseText(
            source,
            new CSharpParseOptions(LanguageVersion.CSharp12)
        );
        var referencePaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(LevelSessionPlayingPhaseTransitionTest).Assembly.Location)
            .Distinct();
        var references = referencePaths
            .Select(path => MetadataReference.CreateFromFile(path))
            .ToArray();
        var compilation = CSharpCompilation.Create(
            "LifecycleProbeBehavior",
            [syntaxTree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );
        using var assemblyStream = new MemoryStream();
        var result = compilation.Emit(assemblyStream);
        if (!result.Success)
        {
            var errors = string.Join(
                "\n",
                result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
            );
            throw new InvalidOperationException(errors);
        }
        File.WriteAllBytes(assemblyPath, assemblyStream.ToArray());
    }

    private static IFileSystem RootFileSystem(string caseDir, string rootName)
    {
        var fs = new PhysicalFileSystem();
        var path = Path.Combine(caseDir, rootName);
        return fs.GetOrCreateSubFileSystem(fs.ConvertPathFromInternal(Path.GetFullPath(path)));
    }

    [Fact]
    public void LoadLevelEntersPlayingPhase()
    {
        // 数据准备阶段，定位最小用例目录，通过 Roslyn 编译测试行为模组源码，
        // 把生成的程序集放入模组目录，并组装行为模组与关卡模组的物理文件系统。
        var caseDir = Path.Combine(
            AppContext.BaseDirectory,
            "TestData",
            nameof(LevelSessionPlayingPhaseTransitionTest),
            "LoadLevelEntersPlayingPhase"
        );
        var behaviorDir = Path.Combine(caseDir, "behaviors");
        var behaviorModDir = Path.Combine(behaviorDir, "LifecycleProbeBehavior");
        CompileBehaviorMod(
            Path.Combine(behaviorModDir, "LevelLifecycleProbeMod.cs"),
            Path.Combine(behaviorModDir, "LifecycleProbeBehavior.dll")
        );
        var folders = new TestFolders(
            new MemoryFileSystem(),
            new MemoryFileSystem(),
            RootFileSystem(caseDir, "behaviors"),
            new MemoryFileSystem(),
            RootFileSystem(caseDir, "levels")
        );
        using var services = new TestGameServices(deviceFixture, folders);
        LifecycleProbeRecorder.ObservedCounts.Clear();
        LifecycleProbeRecorder.ObservedPhases.Clear();

        // 执行被测功能，通过公开会话接口加载测试关卡模组与其中唯一关卡。
        using var session = new GameSession(services);
        var modInfo = session.Mods[0];
        using var modLifetime = session.LoadMod(LevelMod.LoadFrom(modInfo));
        var levelInfo = modLifetime.Value.Levels[0];
        using var level = modLifetime.Value.LoadLevel(levelInfo);

        var phases = new List<LevelPhase>();
        level.World.Query(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            (ref LevelLifecycleState state) => phases.Add(state.Phase)
        );

        // 断言探针至少记录到一次组件数量，确认加载过程中执行过模拟更新。
        Assert.NotEmpty(LifecycleProbeRecorder.ObservedCounts);
        // 断言加载过程中每次观察到的组件数量均为 1。
        Assert.All(LifecycleProbeRecorder.ObservedCounts, count => Assert.Equal(1, count));
        // 断言探针至少记录到一次生命周期阶段。
        Assert.NotEmpty(LifecycleProbeRecorder.ObservedPhases);
        // 断言探针记录到的所有生命周期阶段名称均为 Loading。
        Assert.All(LifecycleProbeRecorder.ObservedPhases, phase => Assert.Equal("Loading", phase));
        // 断言加载完成之后，LevelSession.World 内部恰好存在一个 LevelLifecycleState。
        Assert.Single(phases);
        // 断言这个组件的 Phase 字段等于 Playing。
        Assert.Equal(LevelPhase.Playing, phases[0]);
    }
}
