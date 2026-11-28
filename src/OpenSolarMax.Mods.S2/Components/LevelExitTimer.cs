using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.S2.Components;

/// <summary>
/// 关卡退出计时器组件。
/// 拥有该组件的实体在结局流程开始后倒计时，归零时触发关卡退出
/// </summary>
[Component]
public struct LevelExitTimer : ICountDownTimer
{
    /// <summary>
    /// 剩余时间
    /// </summary>
    public TimeSpan TimeLeft { get; set; }
}
