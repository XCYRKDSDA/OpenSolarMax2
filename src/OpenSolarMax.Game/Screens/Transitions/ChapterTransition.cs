using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Screens;
using OpenSolarMax.Game.UI;

namespace OpenSolarMax.Game.Screens.Transitions;

/// <summary>
/// 从主界面到选关界面或者选关界面内部过渡时, 前一个界面的视觉状态
/// </summary>
/// <param name="PreviewScaling">预览区域的放缩</param>
/// <param name="BackgroundOpacity">背景层透明度</param>
/// <param name="ForegroundOpacity">前景内容透明度</param>
internal record ChapterTransitionSourceState(
    float PreviewScaling,
    float BackgroundOpacity,
    float ForegroundOpacity
);

/// <summary>
/// 从主界面到选关界面或者选关界面内部过渡时, 后一个界面的视觉状态
/// </summary>
/// <param name="PreviewCustomFadeIn">预览区域的内置淡化程度</param>
/// <param name="BackgroundOpacity">背景层透明度</param>
/// <param name="ForegroundOpacity">前景内容透明度</param>
internal record ChapterTransitionTargetState(
    float PreviewCustomFadeIn,
    float BackgroundOpacity,
    float ForegroundOpacity
);

internal record ChapterTransitionContext(
    Texture2D TargetBackground,
    float TargetBackgroundTextureAnchor
);

internal class ChapterTransitionScreen(
    IVisualConfigurableScreen<ChapterTransitionSourceState> prevScreen,
    ITaskLike<IVisualConfigurableScreen<ChapterTransitionTargetState>> nextScreenTask,
    ChapterTransitionContext ctx,
    IUiServices uiServices
) : AsyncTransitionScreenBase(prevScreen, nextScreenTask)
{
    public new IVisualConfigurableScreen<ChapterTransitionSourceState> PrevScreen => prevScreen;

    public new IVisualConfigurableScreen<ChapterTransitionTargetState>? NextScreen =>
        (IVisualConfigurableScreen<ChapterTransitionTargetState>?)base.NextScreen;

    public override void ValidateTarget(Type targetScreenType)
    {
        var requiredTargetType = typeof(IVisualConfigurableScreen<ChapterTransitionTargetState>);
        if (!requiredTargetType.IsAssignableFrom(targetScreenType))
            throw new ArgumentException(
                $"过渡屏幕 {GetType()} 要求目标类型为 {requiredTargetType}, "
                    + $"实际目标类型为 {targetScreenType}.",
                nameof(targetScreenType)
            );
    }

    private const float _firstStageDurationMs = 0.75f;
    private const float _secondStageDurationMs = 0.75f;

    private readonly TimeSpan _firstStageDuration = TimeSpan.FromSeconds(_firstStageDurationMs);
    private readonly TimeSpan _secondStageDuration = TimeSpan.FromSeconds(_secondStageDurationMs);

    private readonly HorizontalScrollingBackground _targetBackground = new(
        uiServices.GraphicsDevice
    )
    {
        Texture = ctx.TargetBackground,
        ControlMode = ScrollingBackgroundControlMode.Manual,
        TextureAnchor = ctx.TargetBackgroundTextureAnchor,
    };

    private enum Stage
    {
        Start,
        First,
        Wait,
        Second,
        Stop,
    }

    private Stage _stage = Stage.Start;

    private TimeSpan _duration = TimeSpan.Zero;

    private static float EaseInOut(float x)
    {
        if (x < 0.5f)
            return MathF.Pow(x * 2, 3) / 2;
        else
            return MathF.Pow(x * 2 - 2, 3) / 2 + 1;
    }

    public override void Update(GameTime gameTime)
    {
        // 执行状态下更新
        if (_stage == Stage.First || _stage == Stage.Second)
        {
            _duration += gameTime.ElapsedGameTime;
        }

        // 按阶段更新前后界面
        (
            _stage switch
            {
                Stage.First => prevScreen as IScreen,
                Stage.Second => NextScreen,
                _ => null,
            }
        )?.Update(gameTime);

        TransitionState = TransitionState.InProgress;

        // 切换内部状态
        if (_stage == Stage.Start)
        {
            // 自动进入第一阶段
            _stage = Stage.First;
            _duration = TimeSpan.Zero;
            prevScreen.EnterConfigurationMode();
        }
        else if (_stage == Stage.First && _duration >= _firstStageDuration)
        {
            // 处于第一阶段且时间足够时, 进入等待阶段
            _stage = Stage.Wait;
            _duration = TimeSpan.Zero;
            prevScreen.ExitConfigurationMode();
        }
        else if (_stage == Stage.Wait && nextScreenTask.IsCompleted)
        {
            // 处于等待阶段且下一个界面加载完成时, 进入第二阶段
            _ = nextScreenTask.Result;
            _stage = Stage.Second;
            _duration = TimeSpan.Zero;
            NextScreen!.EnterConfigurationMode();
        }
        else if (_stage == Stage.Second && _duration >= _secondStageDuration)
        {
            // 处于第二阶段且时间足够时, 结束过渡
            _stage = Stage.Stop;
            _duration = TimeSpan.Zero;
            NextScreen!.ExitConfigurationMode();
            TransitionState = TransitionState.Completed;
        }
    }

    public override void UpdateBackward(GameTime gameTime)
    {
        // 执行状态下更新
        if (_stage == Stage.First || _stage == Stage.Second)
        {
            _duration -= gameTime.ElapsedGameTime;
        }

        // 按阶段更新前后界面
        (
            _stage switch
            {
                Stage.First => prevScreen as IScreen,
                Stage.Second => NextScreen,
                _ => null,
            }
        )?.Update(gameTime);

        TransitionState = TransitionState.InProgress;

        // 切换内部状态
        if (_stage == Stage.Stop)
        {
            // 自动回到第二阶段
            _stage = Stage.Second;
            _duration = _secondStageDuration;
            NextScreen!.EnterConfigurationMode();
        }
        else if (_stage == Stage.Second && _duration <= TimeSpan.Zero)
        {
            // 处于第二阶段且时间归零, 跳过等待, 自动回到第一阶段
            _stage = Stage.First;
            _duration = _firstStageDuration;
            NextScreen!.ExitConfigurationMode();
            prevScreen.EnterConfigurationMode();
        }
        else if (_stage == Stage.First && _duration <= TimeSpan.Zero)
        {
            // 处于第一阶段且时间归零, 回到开始阶段
            _stage = Stage.Start;
            _duration = TimeSpan.Zero;
            prevScreen.ExitConfigurationMode();
            TransitionState = TransitionState.Pending;
        }
    }

    public override void Draw(GameTime gameTime)
    {
        uiServices.GraphicsDevice.Clear(Color.Black);

        if (_stage is Stage.Start or Stage.First or Stage.Wait)
        {
            // 目标视图加载完成后使用目标视图绘制，否则使用内置目标背景。
            // 先画目标界面打底，然后逐渐降低源界面透明度，以实现渐出
            if (NextScreen is { } targetScreen)
            {
                targetScreen.ApplyVisualState(new ChapterTransitionTargetState(1, 1, 0));
                targetScreen.Draw(gameTime);
            }
            else
            {
                _targetBackground.Opacity = 1;
                _targetBackground.Draw(gameTime);
            }

            var progress = _stage switch
            {
                Stage.Start => 0f,
                Stage.First => (float)(_duration / _firstStageDuration),
                Stage.Wait => 1f,
                _ => throw new IndexOutOfRangeException(),
            };

            // 更新前一个界面的视觉效果
            var prevPreviewScaling = 1 + MathF.Pow(progress, 3);
            prevScreen.ApplyVisualState(
                new ChapterTransitionSourceState(
                    prevPreviewScaling,
                    1 - EaseInOut(progress * 0.5f),
                    _stage is Stage.Start or Stage.First ? 1 - MathF.Pow(progress, 3) : 0
                )
            );

            // 绘制前一个界面
            prevScreen.Draw(gameTime);
        }
        else if (_stage is Stage.Second or Stage.Stop)
        {
            // 源视图打底，然后逐渐升高目标界面透明度，以实现渐入
            prevScreen.ApplyVisualState(new ChapterTransitionSourceState(1, 1, 0));
            prevScreen.Draw(gameTime);

            var nextScreen = NextScreen!;
            var progress = _stage is Stage.Stop ? 1 : (float)(_duration / _secondStageDuration);

            // 更新后一个界面的视觉效果
            var nextPreviewFadeIn = MathF.Pow(progress - 1, 3) + 1;
            nextScreen.ApplyVisualState(
                new ChapterTransitionTargetState(
                    nextPreviewFadeIn,
                    EaseInOut(0.5f + progress * 0.5f),
                    nextPreviewFadeIn
                )
            );

            // 绘制后一个界面
            nextScreen.Draw(gameTime);
        }
    }
}
