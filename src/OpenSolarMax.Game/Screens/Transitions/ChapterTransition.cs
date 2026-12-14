using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Screens;
using OpenSolarMax.Game.UI;

namespace OpenSolarMax.Game.Screens.Transitions;

/// <summary>
/// 从主界面到选关界面或者选关界面内部过渡时, 前一个界面的视觉状态
/// </summary>
/// <param name="PreviewScaling">预览区域的放缩</param>
/// <param name="BackgroundTextureAnchor">滚动背景的纹理锚点</param>
/// <param name="BackgroundAnchorInViewport">滚动背景的视口目标点</param>
internal record ChapterTransitionSourceState(
    float PreviewScaling,
    float BackgroundTextureAnchor,
    float BackgroundAnchorInViewport
);

/// <summary>
/// 从主界面到选关界面或者选关界面内部过渡时, 后一个界面的视觉状态
/// </summary>
/// <param name="PreviewCustomFadeIn">预览区域的内置淡化程度</param>
/// <param name="BackgroundTextureAnchor">滚动背景的纹理锚点</param>
/// <param name="BackgroundAnchorInViewport">滚动背景的视口目标点</param>
internal record ChapterTransitionTargetState(
    float PreviewCustomFadeIn,
    float BackgroundTextureAnchor,
    float BackgroundAnchorInViewport
);

internal record ChapterTransitionContext(Texture2D Background);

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

    private ChapterTransitionSourceState? _sourceDefaultState = null;

    private readonly TimeSpan _firstStageDuration = TimeSpan.FromSeconds(_firstStageDurationMs);
    private readonly TimeSpan _secondStageDuration = TimeSpan.FromSeconds(_secondStageDurationMs);

    private readonly RenderTarget2D _renderCache = new(
        uiServices.GraphicsDevice,
        uiServices.GraphicsDevice.PresentationParameters.BackBufferWidth,
        uiServices.GraphicsDevice.PresentationParameters.BackBufferHeight,
        false,
        SurfaceFormat.Color,
        DepthFormat.None,
        0,
        RenderTargetUsage.PreserveContents
    );

    private readonly SpriteBatch _spriteBatch = new(uiServices.GraphicsDevice, 1);

    private readonly HorizontalScrollingBackground _background = new(uiServices.GraphicsDevice)
    {
        Texture = ctx.Background,
        ControlMode = ScrollingBackgroundControlMode.Manual,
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
            _sourceDefaultState = prevScreen.GetDefaultVisualState()!;
            _background.TextureAnchor = _sourceDefaultState.BackgroundTextureAnchor;
            _background.TargetAnchorInViewport = _sourceDefaultState.BackgroundAnchorInViewport;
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
        var originalRenderTargets = uiServices.GraphicsDevice.GetRenderTargets();

        float? alpha = null;

        // 按阶段绘制叠加层
        uiServices.GraphicsDevice.SetRenderTarget(_renderCache);
        uiServices.GraphicsDevice.Clear(Color.Transparent);
        if (_stage is Stage.Start or Stage.First)
        {
            var progress = (float)(_duration / _firstStageDuration);

            // 更新前一个界面的视觉效果
            var prevPreviewScaling = 1 + MathF.Pow(progress, 3);
            prevScreen.ApplyVisualState(
                new ChapterTransitionSourceState(
                    prevPreviewScaling,
                    _sourceDefaultState!.BackgroundTextureAnchor,
                    _sourceDefaultState!.BackgroundAnchorInViewport
                )
            );

            // 绘制前一个界面
            prevScreen.Draw(gameTime);
            alpha = 1 - MathF.Pow(progress, 3);
        }
        else if (_stage is Stage.Second or Stage.Stop)
        {
            var nextScreen = NextScreen!;
            var progress = _stage is Stage.Stop ? 1 : (float)(_duration / _secondStageDuration);

            // 更新后一个界面的视觉效果
            var nextPreviewFadeIn = MathF.Pow(progress - 1, 3) + 1;
            nextScreen!.ApplyVisualState(
                new ChapterTransitionTargetState(
                    nextPreviewFadeIn,
                    _sourceDefaultState!.BackgroundTextureAnchor,
                    _sourceDefaultState!.BackgroundAnchorInViewport
                )
            );

            // 绘制后一个界面
            nextScreen.Draw(gameTime);
            alpha = MathF.Pow(progress - 1, 3) + 1;
        }

        // 画背景
        uiServices.GraphicsDevice.SetRenderTargets(originalRenderTargets);
        uiServices.GraphicsDevice.Clear(Color.Black);
        _background.Draw(gameTime);

        // 叠加界面
        if (alpha is null)
            return;
        _spriteBatch.Begin();
        _spriteBatch.Draw(_renderCache, Vector2.Zero, Color.White * alpha.Value);
        _spriteBatch.End();
    }
}
