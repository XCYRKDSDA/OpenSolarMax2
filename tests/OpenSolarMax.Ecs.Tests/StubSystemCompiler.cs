using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Arch.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs.Systems;
using Scriban;

namespace OpenSolarMax.Ecs.Tests;

/// <summary>
/// 运行时编译桩系统。使用 Scriban 模板把声明数据渲染成 C# 源码，编译成内存程序集并取出类型。
/// 交由拓扑测试及后续需要桩系统的 Ecs 框架测试共用。
/// </summary>
internal static class StubSystemCompiler
{
    /// <summary>
    /// 读取嵌入的 Scriban 模板文本。
    /// </summary>
    private static string LoadTemplate()
    {
        var assembly = typeof(SystemTopologyTests).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            "OpenSolarMax.Ecs.Tests.Templates.TopologyCase.scriban-cs"
        )!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// 使用 Scriban 模板把一组桩系统渲染成完整的 C# 源码，包含标记组件与各系统类。
    /// 模板见 Templates/TopologyCase.scriban-cs，接口与特性按数据原样输出，方法体形状按接口决定。
    /// </summary>
    private static string RenderSource(SystemTopologyTests.SystemSpec[] systems)
    {
        var template = Template.Parse(LoadTemplate());
        if (template.HasErrors)
            throw new InvalidOperationException(string.Join("\n", template.Messages));
        var model = systems.Select(s => new
        {
            name = s.Name,
            @interface = s.Interface,
            attributes = s.Attributes,
        });
        return template.Render(new { systems = model });
    }

    /// <summary>
    /// 运行时编译桩系统源码成内存程序集，加载进可回收的 AssemblyLoadContext。
    /// </summary>
    private static Assembly CompileSystems(SystemTopologyTests.SystemSpec[] systems)
    {
        var tree = CSharpSyntaxTree.ParseText(
            RenderSource(systems),
            new CSharpParseOptions(LanguageVersion.Latest)
        );
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDirectory, "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(World).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(UpdateAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(GameTime).Assembly.Location),
        };
        var compilation = CSharpCompilation.Create(
            "TopologyCase_" + Guid.NewGuid().ToString("N"),
            [tree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Disable
            )
        );
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(
                string.Join(
                    "\n",
                    result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
                )
            );
        stream.Seek(0, SeekOrigin.Begin);
        var context = new AssemblyLoadContext("TopologyCase", isCollectible: true);
        return context.LoadFromStream(stream);
    }

    /// <summary>
    /// 编译桩系统并取出其类型集合。
    /// </summary>
    internal static ImmutableHashSet<Type> CompileSystemTypes(
        SystemTopologyTests.SystemSpec[] systems
    )
    {
        var assembly = CompileSystems(systems);
        return systems
            .Select(s => assembly.GetType("TopologyCase." + s.Name)!)
            .ToImmutableHashSet();
    }
}
