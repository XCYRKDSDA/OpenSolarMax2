using Arch.Core;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Systems.Timing;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

/// <summary>
/// 对临时 dilator 出现事件的阶段时长逐帧倒计时
/// </summary>
[SimulateSystem, Update]
[Tick(typeof(DilatorAppearanceState))]
public sealed class CountDownDilatorAppearanceSystem(World world)
    : CountDownSystemBase<DilatorAppearanceState>(world),
        ITickSystem { }
