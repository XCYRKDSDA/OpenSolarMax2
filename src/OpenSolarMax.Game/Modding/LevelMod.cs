using OpenSolarMax.Game.Level;

namespace OpenSolarMax.Game.Modding;

/// <summary>
/// 已加载的关卡模组：持有模组清单信息与扫描得到的关卡清单
/// </summary>
public sealed record LevelMod(LevelModInfo Info, IReadOnlyList<LevelInfo> Levels)
{
    public static LevelMod LoadFrom(LevelModInfo info)
    {
        var levels = new List<LevelInfo>();
        foreach (var file in info.Levels.EnumerateFiles("*.json"))
        {
            if (file.Name.StartsWith('.'))
                continue;

            var number = file.NameWithoutExtension;
            if (
                number.Length != 2
                || !char.IsAsciiDigit(number[0])
                || !char.IsAsciiDigit(number[1])
                || number == "00"
            )
            {
                throw new InvalidDataException($"关卡文件名 {file.Name} 必须使用 01 至 99 的两位序号。");
            }

            levels.Add(new LevelInfo(number, file));
        }

        levels.Sort((left, right) => StringComparer.Ordinal.Compare(left.Name, right.Name));
        return new LevelMod(info, levels);
    }
}
