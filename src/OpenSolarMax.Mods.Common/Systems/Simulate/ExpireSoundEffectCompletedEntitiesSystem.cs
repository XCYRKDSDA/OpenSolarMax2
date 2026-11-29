using Arch.Buffer;
using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using FMOD.Studio;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Systems;

[SimulateSystem, LateUpdate]
[ReadCurr(typeof(SoundEffect)), DelayedCalc]
public sealed partial class ExpireSoundEffectCompletedEntitiesSystem(World world)
    : IDelayedCalcSystem
{
    [Query]
    [All<ExpireAfterSoundEffectCompleted, SoundEffect>]
    private static void ExpireEntities(
        [Data] CommandBuffer commands,
        Entity entity,
        ref SoundEffect soundEffect
    )
    {
        soundEffect.EventInstance.getPlaybackState(out var playbackState);
        bool soundEffectDone = playbackState == PLAYBACK_STATE.STOPPED;

        if (soundEffectDone)
            commands.Destroy(entity);
    }

    public void Update(CommandBuffer commandBuffer) => ExpireEntitiesQuery(world, commandBuffer);
}
