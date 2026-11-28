using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 公转状态组件。描述当前实体绕其当前轨道公转的实时状态。
/// 属于“状态”类型组件
/// </summary>
[Component]
public struct RevolutionState
{
    /// <summary>
    /// 当前相位
    /// </summary>
    public float Phase;
}
