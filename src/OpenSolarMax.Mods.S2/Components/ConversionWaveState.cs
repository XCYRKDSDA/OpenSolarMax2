using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 转化波的状态
/// </summary>
[Component]
public struct ConversionWaveState
{
    /// <summary>
    /// 当前半径
    /// </summary>
    public float Radius;
}
