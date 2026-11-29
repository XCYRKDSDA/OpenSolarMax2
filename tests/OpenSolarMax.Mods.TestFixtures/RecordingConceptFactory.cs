using Arch.Buffer;
using Arch.Core;
using OpenSolarMax.Ecs.Concept;

namespace OpenSolarMax.Mods.TestFixtures;

/// <summary>
/// 一次概念创建调用。记录概念名（没有名称的创建记为 null）、描述与返回的实体。
/// </summary>
public sealed record ConceptCall(string? Key, IDescription Description, Entity Created);

/// <summary>
/// 记录创建调用的概念工厂替身。每次创建返回一个延迟构造的独立实体，并记录概念名、描述与返回实体。
/// 以便系统功能测试隔离概念工厂，断言创建请求而非真实实体装配。
/// </summary>
public sealed class RecordingConceptFactory : IConceptFactory
{
    public List<ConceptCall> Calls { get; } = [];

    public IReadOnlyDictionary<string, Concept> Concepts { get; } =
        new Dictionary<string, Concept>();

    public Entity Make<T>(World world, CommandBuffer commandBuffer, string key, T description)
        where T : IDescription
    {
        var entity = commandBuffer.Create([]);
        Calls.Add(new ConceptCall(key, description, entity));
        return entity;
    }

    public Entity Make<T>(World world, CommandBuffer commandBuffer, T description)
        where T : IDescription
    {
        var entity = commandBuffer.Create([]);
        Calls.Add(new ConceptCall(null, description, entity));
        return entity;
    }

    public Entity Make(
        World world,
        CommandBuffer commandBuffer,
        string key,
        IDescription description
    ) => throw new NotSupportedException();

    public Entity Make(World world, CommandBuffer commandBuffer, string key) =>
        throw new NotSupportedException();
}
