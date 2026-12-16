namespace OpenSolarMax.Mods.S2.Utils;

internal static class CelestialBodyUtils
{
    /// <summary>
    /// 根据天体的参考半径计算点选命中半径
    /// </summary>
    public static float CalculateHitRadius(float referenceRadius)
    {
        var size = referenceRadius / 64f;

        // S2 的实现方式：size < 0.5 时为 150 * size + (1 - 2 * size) * 50，否则为 150 * size。
        return size < 0.5f ? 50f + 50f * size : 150f * size;
    }
}
