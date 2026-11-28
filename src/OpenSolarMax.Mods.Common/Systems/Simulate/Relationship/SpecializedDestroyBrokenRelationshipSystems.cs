using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Systems;

[SimulateSystem, Reactive]
public sealed class DestroyBrokenTeamRelationshipSystem(EventRegistry registry)
    : DestroyBrokenRelationshipsSystem<InTeam>(registry) { }

[SimulateSystem, Reactive]
public sealed class DestroyBrokenTransformRelationshipSystem(EventRegistry registry)
    : DestroyBrokenRelationshipsSystem<TreeRelationship<RelativeTransform>>(registry) { }

/// <summary>
/// 清理已损坏的 ColorSync 关系。当参与方（父/子）被销毁时，自动清理关系实体。
/// </summary>
[SimulateSystem, Reactive]
public sealed class DestroyBrokenColorSyncRelationshipSystem(EventRegistry registry)
    : DestroyBrokenRelationshipsSystem<TreeRelationship<ColorSync>>(registry) { }

/// <summary>
/// 清理已损坏的阵营继承关系。当参与方（父/子）被销毁时，自动清理关系实体。
/// </summary>
[SimulateSystem, Reactive]
public sealed class DestroyBrokenInTeamTreeRelationshipSystem(EventRegistry registry)
    : DestroyBrokenRelationshipsSystem<TreeRelationship<InTeam>>(registry) { }
