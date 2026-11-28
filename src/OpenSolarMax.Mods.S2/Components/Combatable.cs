using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 战斗能力组件。拥有该组件的阵营可以参与战斗。
/// 字段描述阵营的战斗能力
/// </summary>
[Component]
public struct Combatable
{
    /// <summary>
    /// 舰船每秒造成的伤害值
    /// </summary>
    public float AttackPerShipPerSecond;

    /// <summary>
    /// 每个舰船最大可承受的伤害值
    /// </summary>
    public float MaximumDamagePerShip;
}
