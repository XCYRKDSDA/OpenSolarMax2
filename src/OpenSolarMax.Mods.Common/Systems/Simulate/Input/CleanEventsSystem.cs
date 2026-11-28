using Arch.Buffer;
using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Systems;

[Disable]
[LateUpdate]
[SimulateSystem]
[ReadCurr(typeof(InputEvent))]
[DelayedCalc]
public partial class CleanEventsSystem(World world) : IDelayedCalcSystem
{
    [Query]
    [All<InputEvent>]
    private static void DestroyEvents(Entity entity, [Data] CommandBuffer commandBuffer)
    {
        commandBuffer.Destroy(entity);
    }

    public void Update(CommandBuffer commandBuffer) => DestroyEventsQuery(world, commandBuffer);
}
