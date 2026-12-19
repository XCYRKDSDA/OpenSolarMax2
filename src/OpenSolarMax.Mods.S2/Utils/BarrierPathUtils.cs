using Microsoft.Xna.Framework;

namespace OpenSolarMax.Mods.S2.Utils;

internal static class BarrierPathUtils
{
    public static void ValidateNodeSpacing(Vector2[] points, Vector2 nodeSize)
    {
        var minimumDistance = MathF.Max(nodeSize.X, nodeSize.Y);
        var minimumDistanceSquared = minimumDistance * minimumDistance;
        for (var i = 0; i < points.Length; i++)
        {
            for (var j = i + 1; j < points.Length; j++)
            {
                if (Vector2.DistanceSquared(points[i], points[j]) < minimumDistanceSquared)
                    throw new ArgumentException(
                        $"屏障路径点 {i} 与点 {j} 的距离小于节点尺寸。",
                        nameof(points)
                    );
            }
        }
    }

    public static int GetSegmentCount(Vector2[] points, bool closed) =>
        closed ? points.Length : points.Length - 1;

    public static (Vector2 Head, Vector2 Tail) GetSegment(Vector2[] points, int index) =>
        (points[index], points[(index + 1) % points.Length]);
}
