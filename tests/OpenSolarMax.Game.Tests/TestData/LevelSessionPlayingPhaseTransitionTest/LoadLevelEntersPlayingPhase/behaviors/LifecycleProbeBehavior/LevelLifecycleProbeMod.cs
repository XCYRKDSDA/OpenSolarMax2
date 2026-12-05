using System.Collections.Generic;
using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Declaration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Tests;

namespace OpenSolarMax.Game.Tests.ProbeMod;

public static class ProbeConceptNames
{
    public const string Probe = "probe";
    public const string Dependent = "dependent";
}

[Component]
public struct LifecycleProbeComponent;

[Component]
public struct LifecycleDependentComponent;

[Define(ProbeConceptNames.Probe)]
public abstract class ProbeDefinition : IDefinition
{
    public static Signature Signature { get; } = new(typeof(LifecycleProbeComponent));
}

[Describe(ProbeConceptNames.Probe)]
public sealed class ProbeDescription : IDescription { }

[Apply(ProbeConceptNames.Probe)]
public sealed class ProbeApplier : IApplier<ProbeDescription>
{
    public void Apply(CommandBuffer commandBuffer, Entity entity, ProbeDescription desc) =>
        commandBuffer.Set(in entity, new LifecycleProbeComponent());
}

[SchemaName(ProbeConceptNames.Probe)]
public sealed class ProbeDeclaration : IDeclaration<ProbeDeclaration>
{
    public ProbeDeclaration Aggregate(ProbeDeclaration newCfg) => newCfg;
}

[Translate(ProbeConceptNames.Probe, ProbeConceptNames.Probe)]
public sealed class ProbeTranslator : ITranslator<ProbeDeclaration, ProbeDescription>
{
    public ProbeDescription ToDescription(
        ProbeDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    ) => new();
}

[Define(ProbeConceptNames.Dependent)]
public abstract class DependentDefinition : IDefinition
{
    public static Signature Signature { get; } = new(typeof(LifecycleDependentComponent));
}

[Describe(ProbeConceptNames.Dependent)]
public sealed class DependentDescription : IDescription { }

[Apply(ProbeConceptNames.Dependent)]
public sealed class DependentApplier : IApplier<DependentDescription>
{
    public void Apply(CommandBuffer commandBuffer, Entity entity, DependentDescription desc) =>
        commandBuffer.Set(in entity, new LifecycleDependentComponent());
}

[SchemaName(ProbeConceptNames.Dependent)]
public sealed class DependentDeclaration : IDeclaration<DependentDeclaration>
{
    public string Requirement { get; set; } = string.Empty;

    public IReadOnlyList<string> Requirements => [Requirement];

    public DependentDeclaration Aggregate(DependentDeclaration newCfg) => newCfg;
}

[Translate(ProbeConceptNames.Dependent, ProbeConceptNames.Dependent)]
public sealed class DependentTranslator : ITranslator<DependentDeclaration, DependentDescription>
{
    public DependentDescription ToDescription(
        DependentDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    ) => new();
}

[SimulateSystem, LateUpdate]
[ReadCurr(typeof(LevelLifecycleState))]
public sealed class LifecycleProbeSystem(World world) : ICalcSystem
{
    public void Update()
    {
        var phases = new List<string>();
        world.Query(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            (ref LevelLifecycleState state) => phases.Add(state.Phase.ToString())
        );
        LifecycleProbeRecorder.ObservedCounts.Add(phases.Count);
        LifecycleProbeRecorder.ObservedPhases.AddRange(phases);
    }
}
