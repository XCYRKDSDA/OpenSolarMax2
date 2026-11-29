using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.Common.Components;

/// <summary>
/// 相机组件。描述成像参数
/// </summary>
[Component]
public struct Camera
{
    public float Width;
    public float Height;

    public float ZNear;
    public float ZFar;
}
