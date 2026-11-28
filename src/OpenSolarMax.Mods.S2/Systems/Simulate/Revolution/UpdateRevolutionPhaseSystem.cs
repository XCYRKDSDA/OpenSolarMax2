using System.Runtime.CompilerServices;
using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

/// <summary>
/// 更新公转相位的系统
/// </summary>
[SimulateSystem, Update]
[ReadPrev(typeof(RevolutionOrbit)), Tick(typeof(RevolutionState))]
public sealed partial class UpdateRevolutionPhaseSystem(World world) : ITickSystem
{
    [Query]
    [All<RevolutionOrbit, RevolutionState>]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void UpdateRevolution(
        [Data] GameTime time,
        in RevolutionOrbit orbit,
        ref RevolutionState state
    )
    {
        // 更新旋转状态
        state.Phase += MathF.PI * 2 * (float)time.ElapsedGameTime.TotalSeconds / orbit.Period;
    }

    public void Update(GameTime gameTime) => UpdateRevolutionQuery(world, gameTime);
}
