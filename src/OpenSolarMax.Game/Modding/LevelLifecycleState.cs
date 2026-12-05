namespace OpenSolarMax.Game.Modding;

/// <summary>
/// 关卡生命周期阶段
/// </summary>
public enum LevelPhase
{
    /// <summary>
    /// 关卡内容正在加载
    /// </summary>
    Loading,

    /// <summary>
    /// 关卡正在进行
    /// </summary>
    Playing,

    /// <summary>
    /// 关卡结局已经确认
    /// </summary>
    Finished,

    /// <summary>
    /// 关卡满足退出条件
    /// </summary>
    Exiting,
}

/// <summary>
/// 关卡生命周期状态，每个关卡世界持有一个实体
/// </summary>
public struct LevelLifecycleState
{
    /// <summary>
    /// 当前生命周期阶段
    /// </summary>
    public LevelPhase Phase;
}
