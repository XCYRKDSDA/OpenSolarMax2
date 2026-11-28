using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 生产状态组件。描述星球当前的生产进度
/// </summary>
[Component]
public struct ProductionState()
{
    /// <summary>
    /// 当前舰船的生产进度
    /// </summary>
    public float Progress = 0;

    /// <summary>
    /// 这一帧完成生产的舰船个数
    /// </summary>
    public int ShipsProducedThisFrame = 0;
}
