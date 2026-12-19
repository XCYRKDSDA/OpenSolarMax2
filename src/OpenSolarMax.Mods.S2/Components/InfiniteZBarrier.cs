using Microsoft.Xna.Framework;

namespace OpenSolarMax.Mods.S2.Components;

public struct InfiniteZBarrier
{
    /// <summary>
    /// 障碍路径的点序列
    /// </summary>
    public Vector2[] Points;

    /// <summary>
    /// 是否将路径末点与首点相连
    /// </summary>
    public bool Closed;
}
