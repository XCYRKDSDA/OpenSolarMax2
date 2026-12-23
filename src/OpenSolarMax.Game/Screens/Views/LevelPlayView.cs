using System.ComponentModel;
using System.Reflection;
using Apos.Shapes;
using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;
using Nine.Screens;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Game.Screens.Transitions;
using OpenSolarMax.Game.Screens.ViewModels;
using OpenSolarMax.Game.UI;

namespace OpenSolarMax.Game.Screens.Views;

internal class LevelPlayView
    : ViewBase<LevelPlayViewModel>,
        IVisualConfigurableScreen<GamePlayTransitionTargetState>,
        IVisualConfigurableScreen<LevelRestartTransitionState>
{
    private readonly HorizontalScrollingBackground _background;

    private readonly Desktop _desktop;
    private readonly Panel _rootPanel; // 使用 Panel 作为根控件以支持 WorldView 悬浮动画
    private readonly Dictionary<StateOpacityToggleButton, float> _speedButtonsMap;
    private readonly Widget _worldInputPad;
    private readonly InputPassthroughWidget _embeddingWorldView;
    private InputPassthroughWidget? _floatingWorldView;

    private RenderTarget2D _uiRenderTarget;
    private readonly SpriteBatch _uiSpriteBatch;

    private readonly PauseOverlay _pauseOverlay;
    private GameTime? _frozenRenderTime;
    private bool _wasEscapeDown;

    private RenderTarget2D CreateUiRenderTarget(Point size)
    {
        return new RenderTarget2D(
            UiServices.GraphicsDevice,
            size.X,
            size.Y,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents
        );
    }

    private void ResizeUiRenderTarget(Point size)
    {
        if (_uiRenderTarget.Width == size.X && _uiRenderTarget.Height == size.Y)
            return;

        // 尺寸变化时释放旧目标，防止旧尺寸内容残留。
        _uiRenderTarget.Dispose();
        _uiRenderTarget = CreateUiRenderTarget(size);
    }

    public LevelPlayView(LevelPlayViewModel viewModel, IUiServices uiServices)
        : base(viewModel, uiServices)
    {
        // 背景偏移只由转场写入，无需组件自行收敛
        _background = new HorizontalScrollingBackground(uiServices.GraphicsDevice)
        {
            Texture = viewModel.Background,
            ControlMode = ScrollingBackgroundControlMode.Manual,
        };

        _uiRenderTarget = CreateUiRenderTarget(UiServices.ScreenManager.WindowSize);
        _uiSpriteBatch = new SpriteBatch(uiServices.GraphicsDevice, 1);

        #region 初始化 UI

        _desktop = new Desktop();
        _desktop.ApplyUiScale(UiServices.ScreenManager.WindowSize, UiServices.UiScale);
        _rootPanel = new Panel();
        _desktop.Root = _rootPanel;

        // 世界输入面板：垫在最底层判断输入是否聚焦在游戏世界而非 UI
        _worldInputPad = new Widget()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _rootPanel.Widgets.Add(_worldInputPad);
        _desktop.FocusedKeyboardWidget = _worldInputPad; // 默认将键盘聚焦在游戏世界
        _desktop.WidgetGotKeyboardFocus += (_, e) => // 当无任何控件被键盘聚焦时，默认聚焦回游戏世界
        {
            if (e.Data is null)
                _desktop.FocusedKeyboardWidget = _worldInputPad;
        };

        // 整体的布局网格
        var grid = new Grid()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(15),
            RowsProportions =
            {
                new Proportion { Type = ProportionType.Auto },
                new Proportion { Type = ProportionType.Fill },
                new Proportion { Type = ProportionType.Auto },
            },
            ColumnsProportions =
            {
                new Proportion { Type = ProportionType.Auto },
                new Proportion { Type = ProportionType.Fill },
                new Proportion { Type = ProportionType.Auto },
            },
        };
        _rootPanel.Widgets.Add(grid);

        // 添加关卡固定控件

        // 左上侧按键堆栈
        var leftStack = new HorizontalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumnSpan(leftStack, 3);
        var exitIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonClose"
            )
        );
        var exitButton = new StateOpacityButton(null)
        {
            Content = new Image()
            {
                Renderable = exitIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
            Margin = new Thickness(0, 0, 8, 0),
        };
        exitButton.Click += OnExitButtonClicked;
        var pauseIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonPause"
            )
        );
        var pauseButton = new StateOpacityButton(null)
        {
            Content = new Image()
            {
                Renderable = pauseIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
            Margin = new Thickness(0, 0, 8, 0),
        };
        pauseButton.Click += OnPauseButtonClicked;
        var restartIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonRestart"
            )
        );
        var restartButton = new StateOpacityButton(null)
        {
            Content = new Image()
            {
                Renderable = restartIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
        };
        restartButton.Click += OnRestartButtonClicked;
        leftStack.Widgets.Add(exitButton);
        leftStack.Widgets.Add(pauseButton);
        leftStack.Widgets.Add(restartButton);
        grid.Widgets.Add(leftStack);

        // 右上侧速度按键堆栈
        var rightStack = new HorizontalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Grid.SetColumnSpan(rightStack, 3);
        var slowSpeedIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonSlowSpeed"
            )
        );
        var slowButton = new StateOpacityToggleButton(null)
        {
            Margin = new Thickness(0, 0, 8, 0),
            Content = new Image()
            {
                Renderable = slowSpeedIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
        };
        slowButton.IsToggledChanged += OnSpeedOptionChanged;
        var normalSpeedIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonNormalSpeed"
            )
        );
        var normalButton = new StateOpacityToggleButton(null)
        {
            Margin = new Thickness(0, 0, 8, 0),
            Content = new Image()
            {
                Renderable = normalSpeedIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
        };
        normalButton.IsToggledChanged += OnSpeedOptionChanged;
        var fastSpeedIcon = new IconRegion(
            uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                Content.UIs.Icons_Atlas_json + ":ButtonFastSpeed"
            )
        );
        var fastButton = new StateOpacityToggleButton(null)
        {
            Content = new Image()
            {
                Renderable = fastSpeedIcon,
                Padding = new Thickness(16),
                Color = new Color(0xffaaaaff),
            },
        };
        fastButton.IsToggledChanged += OnSpeedOptionChanged;
        rightStack.Widgets.Add(slowButton);
        rightStack.Widgets.Add(normalButton);
        rightStack.Widgets.Add(fastButton);
        _speedButtonsMap = new Dictionary<StateOpacityToggleButton, float>
        {
            [slowButton] = 0.5f,
            [normalButton] = 1f,
            [fastButton] = 2f,
        };
        grid.Widgets.Add(rightStack);

        // 默认选中正常速度
        normalButton.IsPressed = true;

        // 添加关卡通用界面。关卡UI结构如下:
        //
        // +---------------------------+
        // | +-------+-------+-------+ |
        // | |          Top          | |
        // | +-------+-------+-------+ |
        // | | Left  | World | Right | |
        // | +-------+-------+-------+ |
        // | |        Bottom         | |
        // | +-------+-------+-------+ |
        // +---------------------------+

        // 上方工具栏
        var topPanel = new HorizontalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(topPanel, 0);
        Grid.SetColumn(topPanel, 0);
        Grid.SetColumnSpan(topPanel, 3);
        grid.Widgets.Add(topPanel);

        // 底部工具栏
        var bottomPanel = new HorizontalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(bottomPanel, 2);
        Grid.SetColumn(bottomPanel, 0);
        Grid.SetColumnSpan(bottomPanel, 3);
        grid.Widgets.Add(bottomPanel);

        // 左侧工具栏
        var leftPanel = new VerticalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(leftPanel, 1);
        Grid.SetColumn(leftPanel, 0);
        grid.Widgets.Add(leftPanel);

        // 右侧工具栏
        var rightPanel = new VerticalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetRow(rightPanel, 1);
        Grid.SetColumn(rightPanel, 2);
        grid.Widgets.Add(rightPanel);

        // 世界代理组件。仅用于排版和输入
        _embeddingWorldView = new InputPassthroughWidget()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        Grid.SetRow(_embeddingWorldView, 1);
        Grid.SetColumn(_embeddingWorldView, 0);
        Grid.SetColumnSpan(_embeddingWorldView, 3);
        grid.Widgets.Add(_embeddingWorldView);

        // 将 View 实体上携带的 UI 控件注册到界面
        var allWidgets = new Dictionary<LevelWidgetPosition, List<(int, Widget)>>();
        foreach (var componentType in viewModel.ViewEntity.GetComponentTypes())
        {
            if (
                !componentType.Type.IsSubclassOf(typeof(Widget))
                || componentType.Type.GetCustomAttribute<LevelWidgetAttribute>()
                    is not { } attribute
            )
                continue;

            var pair = (attribute.Order, (Widget)viewModel.ViewEntity.Get(componentType)!);
            if (allWidgets.TryGetValue(attribute.Position, out var widgets))
                widgets.Add(pair);
            else
                allWidgets.Add(attribute.Position, [pair]);
        }
        // 按照 Order 排序
        foreach (var (_, widgets) in allWidgets)
            widgets.Sort();
        // 按顺序注册到对应 panel 中
        foreach (var (position, widgets) in allWidgets)
        {
            var widgetsContainer = position switch
            {
                LevelWidgetPosition.Top => topPanel.Widgets,
                LevelWidgetPosition.Bottom => bottomPanel.Widgets,
                LevelWidgetPosition.Left => leftPanel.Widgets,
                LevelWidgetPosition.Right => rightPanel.Widgets,
                _ => throw new ArgumentOutOfRangeException(nameof(position)),
            };
            foreach (var (_, widget) in widgets)
                widgetsContainer.Add(widget);
        }

        _pauseOverlay = new PauseOverlay(
            uiServices.Assets.Load<ShapeFont>(Content.Fonts.Downlink_gav1_ttf)
        );

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        // 初始化 UI 布局
        _desktop.UpdateLayout();

        #endregion
    }

    private void OnRestartButtonClicked(object? sender, EventArgs e)
    {
        ViewModel.RestartCommand.Execute(null);
    }

    private void OnExitButtonClicked(object? sender, EventArgs e)
    {
        ViewModel.ExitCommand.Execute(null);
    }

    private bool TrySetPaused(bool paused)
    {
        // 屏幕转场期间不接受暂停或恢复
        if (UiServices.ScreenManager.Transitioning)
            return false;

        ViewModel.Paused = paused;
        return true;
    }

    private void OnPauseButtonClicked(object? sender, EventArgs e)
    {
        TrySetPaused(true);
    }

    private void UpdateWorldInputState(bool discardEdges = false)
    {
        // 视图投影使用设备像素客户区坐标，鼠标状态保持同一坐标空间。
        var mouseState = Mouse.GetState();
        ViewModel.World.Query(
            new QueryDescription().WithAll<MouseDeviceState>(),
            (ref MouseDeviceState deviceState) =>
            {
                deviceState.PreviousState = discardEdges ? mouseState : deviceState.State;
                deviceState.State = mouseState;
            }
        );
        var keyboardState = Keyboard.GetState();
        ViewModel.World.Query(
            new QueryDescription().WithAll<KeyboardDeviceState>(),
            (ref KeyboardDeviceState deviceState) =>
            {
                deviceState.PreviousState = discardEdges ? keyboardState : deviceState.State;
                deviceState.State = keyboardState;
            }
        );
    }

    private void ApplyPauseState(bool paused)
    {
        _pauseOverlay.ResetInput();
        _desktop.RefreshInputSnapshot();

        // 恢复时把键盘焦点交还游戏世界，并把世界输入设备状态对齐到当前，丢弃暂停期间积压的滚轮量与按键边沿
        if (paused)
            return;
        _desktop.FocusedKeyboardWidget = _worldInputPad;
        UpdateWorldInputState(discardEdges: true);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.Paused))
            ApplyPauseState(ViewModel.Paused);
    }

    private void OnSpeedOptionChanged(object? sender, EventArgs e)
    {
        if (sender is not StateOpacityToggleButton theButton)
            throw new ArgumentException(null, nameof(sender));

        // 排除本回调因按键取消按下而触发的情况
        if (!theButton.IsToggled)
            return;

        // 锁定当前按键
        theButton.Enabled = false;

        // 将其他按键归零并解锁
        foreach (var button in _speedButtonsMap.Keys.Where(b => b != theButton))
        {
            button.IsPressed = false;
            button.Enabled = true;
        }

        // 通知 ViewModel
        ViewModel.SimulateSpeed = _speedButtonsMap[theButton];
    }

    public override void OnWindowLostFocus()
    {
        base.OnWindowLostFocus();
        TrySetPaused(true);
    }

    public override void OnWindowGotFocus()
    {
        base.OnWindowGotFocus();
        _desktop.RefreshInputSnapshot();
        _wasEscapeDown = Keyboard.GetState().IsKeyDown(Keys.Escape);
    }

    public override void OnWindowSizeChanged(Point size)
    {
        base.OnWindowSizeChanged(size);
        ResizeUiRenderTarget(size);
        _desktop.ApplyUiScale(size, UiServices.UiScale);
        _desktop.UpdateLayout();
    }

    protected override void OnUiScaleChanged(float uiScale)
    {
        base.OnUiScaleChanged(uiScale);
        var size = UiServices.ScreenManager.WindowSize;
        ResizeUiRenderTarget(size);
        _desktop.ApplyUiScale(size, uiScale);
        _desktop.UpdateLayout();
    }

    public override void OnActivated()
    {
        base.OnActivated();

        _desktop.RefreshInputSnapshot();
        _wasEscapeDown = Keyboard.GetState().IsKeyDown(Keys.Escape);
    }

    public override void Update(GameTime gameTime)
    {
        // 如果正在过渡或者在暂停状态，则关闭输入
        var inputEnabled = !UiServices.ScreenManager.Transitioning && !ViewModel.Paused;

        // 独立判断是否按下了 esc 以驱动暂停
        var escapeDown = Keyboard.GetState().IsKeyDown(Keys.Escape);
        if (escapeDown && !_wasEscapeDown)
            TrySetPaused(!ViewModel.Paused);
        _wasEscapeDown = escapeDown;

        // TODO: 这里其实不该广播，只应当设置对应的那个 View 实体

        // 强行处理一次输入
        // _desktop.UpdateInput(); UpdateInput() 只修改状态不触发事件，但这就导致 Render() 中再次 UpdateInput() 后丢失了一些事件
        var focusState = new InputFocusState
        {
            MouseFocused = inputEnabled && _worldInputPad.IsMouseInside,
            KeyboardFocused = inputEnabled && _worldInputPad.IsKeyboardFocused,
        };
        ViewModel.World.Query(
            new QueryDescription().WithAll<InputFocusState>(),
            (ref InputFocusState focusState2) => focusState2 = focusState
        );

        if (inputEnabled)
        {
            // 未暂停时正常同步输入到关卡世界
            UpdateWorldInputState();
        }

        if (ViewModel.Paused)
        {
            _pauseOverlay.UpdateInput();
            if (_pauseOverlay.WasClicked)
                ViewModel.Paused = false;
        }

        base.Update(gameTime);
    }

    public override void Draw(GameTime gameTime)
    {
        // 先画背景
        _background.Draw(gameTime);

        // 再画世界
        _desktop.UpdateLayout(); // 强行排版一次
        var worldView = _floatingWorldView ?? _embeddingWorldView; // 优先选用悬浮的世界视图控件以应用动画
        var worldOrigin = worldView.ToGlobal(Point.Zero);
        var worldEnd = worldView.ToGlobal(
            new Point(worldView.ActualBounds.Width, worldView.ActualBounds.Height)
        );
        var viewport = new Viewport(new Rectangle(worldOrigin, worldEnd - worldOrigin));
        ViewModel.World.Query(
            new QueryDescription().WithAll<Viewport, RenderSettings>(),
            (ref Viewport viewport2, ref RenderSettings renderSettings) =>
            {
                viewport2 = viewport;
                renderSettings.Opacity = worldView.Opacity;
            }
        );
        var renderTime = gameTime;
        if (ViewModel.Paused)
        {
            // 首次进入暂停时冻结渲染时间，UI 动画停在原处，但是渲染仍然每帧进行
            _frozenRenderTime ??= new GameTime { TotalGameTime = gameTime.TotalGameTime };
            renderTime = _frozenRenderTime;
        }
        else
            _frozenRenderTime = null;
        ViewModel.RenderSystem.Update(renderTime);

        var gd = UiServices.GraphicsDevice;
        var oldRenderTargets = gd.GetRenderTargets();
        gd.SetRenderTarget(_uiRenderTarget);
        gd.Clear(Color.Black);
        // 暂停或转场期间 UI 只绘制不处理输入
        if (ViewModel.Paused || UiServices.ScreenManager.Transitioning)
            _desktop.RenderVisual();
        else
            _desktop.Render();
        gd.SetRenderTargets(oldRenderTargets);

        _uiSpriteBatch.Begin(blendState: BlendState.Additive);
        _uiSpriteBatch.Draw(_uiRenderTarget, Vector2.Zero, Color.White * worldView.Opacity);
        _uiSpriteBatch.End();

        if (ViewModel.Paused)
            _pauseOverlay.Draw(gd, UiServices.ShapeBatch);
    }

    public override void Dispose()
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _uiRenderTarget.Dispose();
        _uiSpriteBatch.Dispose();
        base.Dispose();
    }

    #region LevelRestartTransitionState

    void IVisualConfigurable<LevelRestartTransitionState>.EnterConfigurationMode()
    {
        _desktop.RefreshInputSnapshot();

        // 创建悬浮世界视图控件
        _floatingWorldView = new InputPassthroughWidget();
        _rootPanel.Widgets.Add(_floatingWorldView);
    }

    void IVisualConfigurable<LevelRestartTransitionState>.ExitConfigurationMode()
    {
        // 移除悬浮视图控件
        _rootPanel.Widgets.Remove(_floatingWorldView);
        _floatingWorldView = null;
    }

    LevelRestartTransitionState IVisualConfigurable<LevelRestartTransitionState>.GetDefaultVisualState() =>
        new(1, 1, _background.TextureAnchor, _background.TargetAnchorInViewport);

    void IVisualConfigurable<LevelRestartTransitionState>.ApplyVisualState(
        LevelRestartTransitionState state
    )
    {
        _floatingWorldView!.Opacity = state.Opacity;

        // 以嵌入视图的区域为基准，计算居中缩放后的世界渲染区域
        var worldBounds = new Rectangle(
            _desktop.ToLocal(_embeddingWorldView.ToGlobal(Point.Zero)),
            _embeddingWorldView.ActualBounds.Size
        );
        var scaledWidth = (int)MathF.Round(worldBounds.Width * state.WorldScaling);
        var scaledHeight = (int)MathF.Round(worldBounds.Height * state.WorldScaling);
        _floatingWorldView!.Left = worldBounds.X + (worldBounds.Width - scaledWidth) / 2;
        _floatingWorldView!.Top = worldBounds.Y + (worldBounds.Height - scaledHeight) / 2;
        _floatingWorldView!.Width = scaledWidth;
        _floatingWorldView!.Height = scaledHeight;

        _background.TextureAnchor = state.BackgroundTextureAnchor;
        _background.TargetAnchorInViewport = state.BackgroundAnchorInViewport;
    }

    #endregion

    #region GamePlayTransitionTargetState

    void IVisualConfigurable<GamePlayTransitionTargetState>.EnterConfigurationMode()
    {
        _desktop.RefreshInputSnapshot();

        // 创建悬浮世界视图控件
        _floatingWorldView = new InputPassthroughWidget();
        _rootPanel.Widgets.Add(_floatingWorldView);

        // 世界更新速度归零
        ViewModel.SimulateSpeed = 0;
    }

    void IVisualConfigurable<GamePlayTransitionTargetState>.ExitConfigurationMode()
    {
        // 移除悬浮视图控件
        _rootPanel.Widgets.Remove(_floatingWorldView);
        _floatingWorldView = null;
    }

    GamePlayTransitionTargetState IVisualConfigurable<GamePlayTransitionTargetState>.GetDefaultVisualState()
    {
        var targetPreviewLocation = new Rectangle(
            _desktop.ToLocal(_embeddingWorldView.ToGlobal(Point.Zero)),
            _embeddingWorldView.ActualBounds.Size
        );
        var currentSpeed = _speedButtonsMap.First(b => b.Key.IsToggled).Value;
        return new GamePlayTransitionTargetState(
            targetPreviewLocation,
            currentSpeed,
            _background.TextureAnchor,
            _background.TargetAnchorInViewport
        );
    }

    void IVisualConfigurable<GamePlayTransitionTargetState>.ApplyVisualState(
        GamePlayTransitionTargetState state
    )
    {
        // 设置悬浮视图控件的位置
        _floatingWorldView!.Left = state.WorldRenderRegion.Left;
        _floatingWorldView!.Top = state.WorldRenderRegion.Top;
        _floatingWorldView!.Width = state.WorldRenderRegion.Width;
        _floatingWorldView!.Height = state.WorldRenderRegion.Height;

        // 设置世界仿真速度
        ViewModel.SimulateSpeed = state.WorldSpeed;

        // 设置背景位置
        _background.TextureAnchor = state.BackgroundTextureAnchor;
        _background.TargetAnchorInViewport = state.BackgroundAnchorInViewport;
    }

    #endregion
}
