using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 可生产组件。
/// 拥有该组件的阵营可以进行生产。
/// 字段描述生产一个该阵营舰船需要的工作量
/// </summary>
[Component]
public struct Producible
{
    /// <summary>
    /// 生产该类型舰船需要的工作量
    /// </summary>
    public float WorkloadPerShip;
}
