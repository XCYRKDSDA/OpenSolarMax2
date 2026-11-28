using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 记录星球的参照尺寸的组件
/// </summary>
[Component]
public struct ReferenceSize
{
    public float Radius;
}
