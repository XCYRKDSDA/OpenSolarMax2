using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
///  Ship 当前所处的死亡阶段
/// </summary>
public enum DeathState
{
    /// <summary>
    /// 存活，正常参与游戏逻辑
    /// </summary>
    Alive,

    /// <summary>
    /// 濒死，停止参与游戏逻辑，等待播放死亡特效
    /// </summary>
    Dying,

    /// <summary>
    /// 已死亡，特效已播放完毕，等待销毁
    /// </summary>
    Dead,
}

/// <summary>
///  Ship 死亡状态组件。
/// 所有 Ship 出生时即携带此组件，<see cref="State"/> 初始为 <see cref="DeathState.Alive"/>
/// </summary>
[Component]
public struct ShipDeathState
{
    public DeathState State;
}
