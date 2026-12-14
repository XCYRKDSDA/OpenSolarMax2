using Microsoft.Xna.Framework;
using Nine.Screens;

namespace OpenSolarMax.Game.Screens.Transitions;

/// <summary>
/// 重新开始关卡时，关卡界面的视觉状态。
/// </summary>
/// <param name="WorldScaling">关卡世界的缩放比例</param>
/// <param name="Opacity">关卡世界与界面的透明度</param>
/// <param name="BackgroundTextureAnchor">滚动背景的纹理锚点</param>
/// <param name="BackgroundAnchorInViewport">滚动背景的视口目标点</param>
internal record LevelRestartTransitionState(
    float WorldScaling,
    float Opacity,
    float BackgroundTextureAnchor,
    float BackgroundAnchorInViewport
);

/// <summary>
/// 关卡重启转场：先淡出旧界面，等待新关卡加载完成，再缩放并淡入新界面。
/// </summary>
internal class LevelRestartTransitionScreen : AsyncTransitionScreenBase
{
    private readonly ITaskLike<
        IVisualConfigurableScreen<LevelRestartTransitionState>
    > _nextScreenTask;

    public LevelRestartTransitionScreen(
        IVisualConfigurableScreen<LevelRestartTransitionState> prevScreen,
        ITaskLike<IVisualConfigurableScreen<LevelRestartTransitionState>> nextScreenTask,
        IUiServices uiServices
    )
        : base(prevScreen, nextScreenTask)
    {
        _nextScreenTask = nextScreenTask;
        _ = uiServices; // 消除警告
    }

    private IVisualConfigurableScreen<LevelRestartTransitionState> SourceScreen =>
        (IVisualConfigurableScreen<LevelRestartTransitionState>)PrevScreen;

    private IVisualConfigurableScreen<LevelRestartTransitionState>? TargetScreen =>
        (IVisualConfigurableScreen<LevelRestartTransitionState>?)base.NextScreen;

    public override void ValidateTarget(Type targetScreenType)
    {
        var requiredTargetType = typeof(IVisualConfigurableScreen<LevelRestartTransitionState>);
        if (!requiredTargetType.IsAssignableFrom(targetScreenType))
            throw new ArgumentException(
                $"过渡屏幕 {GetType()} 要求目标类型为 {requiredTargetType}, "
                    + $"实际目标类型为 {targetScreenType}.",
                nameof(targetScreenType)
            );
    }

    public override void Retarget(IScreen nextScreen)
    {
        base.Retarget(nextScreen);
        _targetDefaultState = null;
    }

    private static readonly TimeSpan _fadeOutDuration = TimeSpan.FromSeconds(0.1);
    private static readonly TimeSpan _fadeInDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Start 准备淡出旧界面；FadeOut 淡出旧界面；Wait 等待异步页面；FadeIn 淡入新界面；Stop 完成转场。
    /// </summary>
    private enum Stage
    {
        Start,
        FadeOut,
        Wait,
        FadeIn,
        Stop,
    }

    private Stage _stage = Stage.Start;
    private TimeSpan _duration = TimeSpan.Zero;
    private LevelRestartTransitionState? _sourceDefaultState;
    private LevelRestartTransitionState? _targetDefaultState;

    public override void OnActivated()
    {
        base.OnActivated();

        // 在首次更新和绘制前准备旧界面的视觉配置
        SourceScreen.EnterConfigurationMode();
        _sourceDefaultState = SourceScreen.GetDefaultVisualState();
    }

    public override void OnDeactivated()
    {
        // 转场结束时让两个界面退出配置模式，恢复各自的默认视觉状态。
        SourceScreen.ExitConfigurationMode();
        TargetScreen?.ExitConfigurationMode();
        base.OnDeactivated();
    }

    private static float EaseInOut(float x)
    {
        if (x < 0.5)
            return MathF.Pow(x * 2, 3) / 2;
        else
            return MathF.Pow(x * 2 - 2, 3) / 2 + 1;
    }

    private LevelRestartTransitionState CreateTargetState(
        IVisualConfigurableScreen<LevelRestartTransitionState> nextScreen
    )
    {
        // 背景不参与重启动画，沿用旧界面的锚点，避免加载期间背景位置发生变化。
        var sourceDefaultState = _sourceDefaultState!;
        return nextScreen.GetDefaultVisualState()! with
        {
            BackgroundTextureAnchor = sourceDefaultState.BackgroundTextureAnchor,
            BackgroundAnchorInViewport = sourceDefaultState.BackgroundAnchorInViewport,
        };
    }

    public override void Update(GameTime gameTime)
    {
        // 加载失败时立刻抛出异常
        if (_nextScreenTask.IsFaulted || _nextScreenTask.IsCanceled)
            _ = _nextScreenTask.Result;

        // 只有淡出和淡入推进时间，等待异步加载不消耗动画时长。
        if (_stage is Stage.FadeOut or Stage.FadeIn)
            _duration += gameTime.ElapsedGameTime;

        // 淡出期只更新旧界面，淡入期只更新新界面；等待加载时不更新任何一个界面。
        (
            _stage switch
            {
                Stage.FadeOut => SourceScreen,
                Stage.FadeIn => _duration < _fadeInDuration ? TargetScreen : null,
                _ => null,
            }
        )?.Update(gameTime);

        TransitionState = TransitionState.InProgress;

        if (_stage == Stage.Start)
        {
            _stage = Stage.FadeOut;
            _duration = TimeSpan.Zero;
        }
        else if (_stage == Stage.FadeOut && _duration >= _fadeOutDuration)
        {
            _stage = Stage.Wait;
            _duration = TimeSpan.Zero;
        }
        else if (_stage == Stage.Wait && _nextScreenTask.IsCompleted)
        {
            _ = _nextScreenTask.Result;
            _stage = Stage.FadeIn;
            _duration = TimeSpan.Zero;
            var nextScreen = TargetScreen!;
            nextScreen.EnterConfigurationMode();
            _targetDefaultState = CreateTargetState(nextScreen);
        }
        else if (_stage == Stage.FadeIn && _duration >= _fadeInDuration)
        {
            _stage = Stage.Stop;
            _duration = TimeSpan.Zero;
            TransitionState = TransitionState.Completed;
        }
    }

    public override void Draw(GameTime gameTime)
    {
        if (_stage is Stage.Start or Stage.FadeOut or Stage.Wait)
        {
            var sourceState = _sourceDefaultState ?? SourceScreen.GetDefaultVisualState()!;
            var opacity = _stage switch
            {
                Stage.FadeOut => 1
                    - EaseInOut(Math.Clamp((float)(_duration / _fadeOutDuration), 0, 1)),
                Stage.Wait => 0,
                _ => 1,
            };
            // 旧界面只改变透明度，世界缩放和背景锚点保持默认值。
            SourceScreen.ApplyVisualState(sourceState with { Opacity = opacity });
            SourceScreen.Draw(gameTime);
            return;
        }

        var nextScreen = TargetScreen!;
        var targetState = _targetDefaultState ?? CreateTargetState(nextScreen);
        if (_stage == Stage.FadeIn)
        {
            // 新界面从 70% 缩放和完全透明淡入；背景锚点已沿用旧界面。
            var progress = EaseInOut(Math.Clamp((float)(_duration / _fadeInDuration), 0, 1));
            nextScreen.ApplyVisualState(
                targetState with
                {
                    WorldScaling = 0.7f + 0.3f * progress,
                    Opacity = progress,
                }
            );
        }
        else
            nextScreen.ApplyVisualState(targetState);

        nextScreen.Draw(gameTime);
    }
}
