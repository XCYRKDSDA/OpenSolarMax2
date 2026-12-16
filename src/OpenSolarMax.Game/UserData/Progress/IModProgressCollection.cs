namespace OpenSolarMax.Game.UserData.Progress;

/// <summary>
/// 模组进度集合接口，按模组标识索引关卡进度
/// </summary>
public interface IModProgressCollection
{
    /// <summary>
    /// 获取指定模组的关卡进度；不存在时创建并返回空进度
    /// </summary>
    IModLevelProgress this[string modId] { get; }
}
