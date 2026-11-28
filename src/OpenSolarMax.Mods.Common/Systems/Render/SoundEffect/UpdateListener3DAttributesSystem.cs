using Arch.Core;
using Arch.System;
using Arch.System.SourceGenerator;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using Fmod3DAttributes = FMOD.ATTRIBUTES_3D;
using FmodSystem = FMOD.Studio.System;

namespace OpenSolarMax.Mods.Common.Systems;

/// <summary>
/// 设置监听器3D属性的系统，
/// 负责将FMOD.Studio.System的位置同步到Fmod体系中
/// </summary>
[RenderSystem, LateUpdate]
[ReadCurr(typeof(Camera)), ReadCurr(typeof(AbsoluteTransform)), Calc(typeof(FmodSystem))]
[FineWith(
    typeof(UpdateFmod3DSettingsSystem),
    "两者各自设置监听器属性与3D设置，互不冲突",
    typeof(FmodSystem)
)]
public sealed partial class UpdateListener3DAttributesSystem(World world) : ICalcSystem
{
    public void Update() => SetHearer3DAttributesQuery(world);

    [Query]
    [All<FmodSystem, AbsoluteTransform, Camera>]
    private static void SetHearer3DAttributes(
        ref FmodSystem fmodSystem,
        in AbsoluteTransform transform,
        in Camera camera
    )
    {
        fmodSystem.setListenerAttributes(
            0,
            new Fmod3DAttributes()
            {
                forward =
                {
                    x = 0,
                    y = 0,
                    z = 1,
                },
                position =
                {
                    x = transform.Translation.X,
                    y = transform.Translation.Y,
                    z = camera.Width / 2 / 1.7320508f,
                },
                up =
                {
                    x = 0,
                    y = 1,
                    z = 0,
                },
                velocity =
                {
                    x = 0,
                    y = 0,
                    z = 0,
                },
            }
        );
    }
}
