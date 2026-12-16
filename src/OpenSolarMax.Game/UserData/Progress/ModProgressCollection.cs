using System.Collections;

namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 按模组标识索引关卡进度，访问不存在的模组时创建空进度
/// </summary>
internal sealed class ModProgressCollection(LevelProgressService service)
    : IModProgressCollection,
        IEnumerable<KeyValuePair<string, ModLevelProgress>>
{
    private readonly Dictionary<string, ModLevelProgress> _items = new(StringComparer.Ordinal);

    public IModLevelProgress this[string modId]
    {
        get
        {
            if (_items.TryGetValue(modId, out var progress))
                return progress;

            progress = new ModLevelProgress(service);
            _items.Add(modId, progress);
            return progress;
        }
    }

    public void Add(string modId, ModLevelProgress progress) => _items.Add(modId, progress);

    public IEnumerator<KeyValuePair<string, ModLevelProgress>> GetEnumerator() =>
        _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
