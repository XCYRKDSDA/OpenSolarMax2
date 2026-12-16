namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 内容变化时触发保存的关卡名称集合
/// </summary>
internal sealed class AutoSaveLevelSet(LevelProgressService service, IEnumerable<string> items)
    : HashSet<string>(items, StringComparer.Ordinal),
        ISet<string>
{
    public new bool Add(string item)
    {
        if (!base.Add(item))
            return false;

        service.Save();
        return true;
    }

    void ICollection<string>.Add(string item) => Add(item);

    public new bool Remove(string item)
    {
        if (!base.Remove(item))
            return false;

        service.Save();
        return true;
    }

    public new void Clear()
    {
        if (Count == 0)
            return;

        base.Clear();
        service.Save();
    }

    public new void UnionWith(IEnumerable<string> other)
    {
        var count = Count;
        base.UnionWith(other);
        if (Count != count)
            service.Save();
    }

    public new void IntersectWith(IEnumerable<string> other)
    {
        var count = Count;
        base.IntersectWith(other);
        if (Count != count)
            service.Save();
    }

    public new void ExceptWith(IEnumerable<string> other)
    {
        var count = Count;
        base.ExceptWith(other);
        if (Count != count)
            service.Save();
    }

    public new void SymmetricExceptWith(IEnumerable<string> other)
    {
        var changed = false;
        foreach (var item in other)
        {
            changed = true;
            if (!base.Remove(item))
                base.Add(item);
        }

        if (changed)
            service.Save();
    }
}
