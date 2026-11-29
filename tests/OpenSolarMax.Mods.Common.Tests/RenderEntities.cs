using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Tests;

/// <summary>
/// 渲染测试的实体夹具。创建相机实体与可绘制实体，交由绘制系统测试共用。
/// </summary>
internal static class RenderEntities
{
    /// <summary>
    /// 创建一个相机实体，携带指定的世界到 NDC 投影与渲染设置。
    /// </summary>
    internal static Entity AddCamera(World world, RenderSettings settings, Matrix worldToNdc)
    {
        var camera = world.Create();
        camera.Add(new Projection { WorldToNdc = worldToNdc }, settings);
        return camera;
    }

    /// <summary>
    /// 创建一个位于指定世界位置的实体，携带绝对变换，以便后续添加精灵或形状组件。
    /// </summary>
    internal static Entity AddDrawable(World world, Vector3 position)
    {
        var entity = world.Create();
        entity.Add(new AbsoluteTransform(position, Quaternion.Identity));
        return entity;
    }
}
