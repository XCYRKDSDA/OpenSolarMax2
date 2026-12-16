using OpenSolarMax.Game.Level;

namespace OpenSolarMax.Game.Modding;

/// <summary>
/// 已加载的关卡模组：持有模组清单信息与扫描得到的关卡清单
/// </summary>
public sealed record LevelMod(LevelModInfo Info, IReadOnlyList<LevelInfo> Levels)
{
    public static LevelMod LoadFrom(LevelModInfo info) =>
        new(
            info,
            info.Levels.EnumerateFiles("*.json")
                .Where(file => !file.Name.StartsWith('.'))
                .Select(file => new LevelInfo(file.NameWithoutExtension, file))
                .ToList()
        );
}
