using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.TextureAtlases;
using Myra.Graphics2D.UI;
using Nine.Screens;
using OneOf;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Screens.Transitions;
using OpenSolarMax.Game.Screens.ViewModels;
using OpenSolarMax.Game.UI;
using OpenSolarMax.Game.Utils;

namespace OpenSolarMax.Game.Screens.Views;

internal class MenuLikeView
    : ViewBase<IMenuLikeViewModel>,
        IVisualConfigurableScreen<GamePlayTransitionSourceState>,
        IVisualConfigurableScreen<ChapterTransitionSourceState>,
        IVisualConfigurableScreen<ChapterTransitionTargetState>,
        IQueryAttributable
{
    private readonly Desktop _desktop;
    private readonly Panel _rootPanel; // 使用 Panel 作为根控件以支持预览悬浮动画
    private readonly HorizontalScrollingBackground _pageBackground;
    private readonly HorizontalScrollingBackground _primaryBackground,
        _secondaryBackground;

    // 相对间距未声明倍数时使用的默认倍率
    private const float _defaultMultiplier = 2;

    private readonly Button _backwardButton;
    private readonly CustomHorizontalScrollViewer _scrollViewer;

    private Widget? _primaryPart;
    private Widget? _secondaryPart;
    private FadableImage? _floatingPreview;

    // 暂存的 reveal 条目索引, 在本界面激活时应用
    private int? _pendingRevealIndex;

    private float _commonBackgroundAlpha = 1;

    #region 曝光相关

    private SpriteBatch? _exposureSpriteBatch;
    private Texture2D? _exposureWhiteBase;

    // 默认曝光量, 最开始为 1, 即全屏全白. 随着时间衰减到 0
    private float _exposure = 1;

    // 曝光量下降速度, 默认为 0.125, 即 8 秒完成曝光动画; 快的速度是慢的的 6 倍
    private const float _exposureFadeSpeedSlow = 1f / 8;
    private const float _exposureFadeSpeedFast = 6f / 8;

    private readonly Vector2 _exposureCenter = Vector2.Zero;

    #endregion

    public MenuLikeView(IMenuLikeViewModel viewModel, bool enableExposure, IUiServices uiServices)
        : base(viewModel, uiServices)
    {
        _desktop = new Desktop();
        _desktop.ApplyUiScale(UiServices.ScreenManager.WindowSize, UiServices.UiScale);
        _rootPanel = new Panel();
        _desktop.Root = _rootPanel;

        _pageBackground = new HorizontalScrollingBackground(MyraEnvironment.GraphicsDevice)
        {
            Texture = viewModel.PageBackground,
        };
        // 主、次背景的实际位移完全跟随页面背景，不再有独立的收敛状态
        _primaryBackground = new HorizontalScrollingBackground(MyraEnvironment.GraphicsDevice)
        {
            Texture = viewModel.PrimaryItemBackground,
            ControlMode = ScrollingBackgroundControlMode.Manual,
        };
        _secondaryBackground = new HorizontalScrollingBackground(MyraEnvironment.GraphicsDevice)
        {
            Texture = viewModel.SecondaryItemBackground,
            ControlMode = ScrollingBackgroundControlMode.Manual,
        };

        if (enableExposure)
        {
            // 创建曝光渲染工具
            _exposureSpriteBatch = new SpriteBatch(uiServices.GraphicsDevice, 1);
            _exposureWhiteBase = uiServices.Assets.Load<Texture2D>(Content.Textures.Pixel_bmp);
        }

        // 顶栏
        var topPanel = new Panel()
        {
            Margin = new Thickness(20, 20, 20, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _backwardButton = new Button(null)
        {
            Content = new Image()
            {
                Renderable = ToMyra(
                    uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                        Content.UIs.IconsAtlas_json + ":BackBtn_Idle"
                    )
                ),
                OverRenderable = ToMyra(
                    uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                        Content.UIs.IconsAtlas_json + ":BackBtn_Pressed"
                    )
                ),
                PressedRenderable = ToMyra(
                    uiServices.Assets.Load<Nine.Graphics.TextureRegion>(
                        Content.UIs.IconsAtlas_json + ":BackBtn_Pressed"
                    )
                ),
            },
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = viewModel.BackwardCommand is not null,
            Enabled = viewModel.BackwardCommand is not null,
        };
        _backwardButton.Click += OnBackwardButtonClicked;
        topPanel.Widgets.Add(_backwardButton);

        // 查看器
        _scrollViewer = new CustomHorizontalScrollViewer()
        {
            Margin = new Thickness(20, 0, 20, 20),
        };
        _scrollViewer.Confirmed += ScrollViewerOnConfirmed;

        var scrolling = viewModel.BackgroundScrolling;
        _pageBackground.TextureAnchor = ResolveBackgroundTextureAnchor(
            scrolling,
            1,
            viewModel.InitializeIndex
        );

        var grid = new Grid();
        grid.RowsProportions.Add(Proportion.Auto);
        grid.RowsProportions.Add(Proportion.Fill);
        Grid.SetRow(topPanel, 0);
        Grid.SetRow(_scrollViewer, 1);
        grid.Widgets.Add(topPanel);
        grid.Widgets.Add(_scrollViewer);

        _rootPanel.Widgets.Add(grid);

        // 初步注册内容

        foreach (var name in viewModel.Items)
            _scrollViewer.Widgets.Add(GenerateLabel(name));

        if (_scrollViewer.Widgets.Count > 0)
        {
            _scrollViewer.TargetIndex = viewModel.PrimaryItemIndex;
            // 写入聚焦状态使导航条立即跳转到目标条目精准居中处
            _scrollViewer.Focus = new FocusState(viewModel.PrimaryItemIndex, 0);
        }
        // 放在初始 Focus 设置之后，避免构造期 Focus 写入触发 Scrolled，把初始焦点位移再次累加到已初始化的纹理锚点
        _scrollViewer.Scrolled += ScrollViewerOnScrolled;
        ShowItemPreview(viewModel.PrimaryItemPreview, ref _primaryPart);

        // 绑定 view model

        viewModel.Items.CollectionChanged += ViewModelItemsOnCollectionChanged;
        viewModel.PropertyChanged += ViewModelOnPropertyChanged;

        _desktop.UpdateLayout();

        // 进入界面即把键盘焦点交给查看器，方向键与确认键无需先点击
        _scrollViewer.SetKeyboardFocus();

        UpdateBackgroundOpacities();
    }

    private static TextureRegion ToMyra(Nine.Graphics.TextureRegion region) =>
        new(region.Texture, region.Bounds);

    private Label GenerateLabel(string name) =>
        new()
        {
            Text = name,
            TextAlign = TextHorizontalAlignment.Center,
            TextColor = new Color(0xff, 0xcc, 0xe5, 0xff),
            Font = UiServices.Assets.Load<FontSystem>(Content.Fonts.Downlink_gav1_ttf).GetFont(40),
        };

    /// <summary>
    /// 设置预览位置控件的不透明度。控件存在并完成设置时返回 true，否则返回 false。
    /// 只改不透明度，不改动显示状态：不透明度为 0 的控件仍参与布局，过渡需要读取它的边界
    /// </summary>
    private static bool TrySetPartOpacity(Widget? part, float opacity)
    {
        if (part is null)
            return false;
        part.Opacity = opacity;
        return true;
    }

    /// <summary>
    /// 设置预览位置控件的淡入程度。仅 <see cref="FadableImage"/> 保存淡入程度并在绘制时应用，
    /// 设置成功返回 true；其他控件没有淡入程度，不改动控件并返回 false
    /// </summary>
    private static bool TrySetPartFadeIn(Widget? part, float fadeIn)
    {
        if (part is not FadableImage image)
            return false;
        image.FadeIn = fadeIn;
        return true;
    }

    /// <summary>
    /// 按当前滚动位置更新两个预览位置控件的显示效果：主条目内容随偏离焦点的程度淡出，次条目位置不显示
    /// </summary>
    private void UpdatePartEffect()
    {
        var focus = _scrollViewer.Focus;
        var absOffset = double.IsNaN(focus.NormalizedOffset) ? 0 : Math.Abs(focus.NormalizedOffset);
        var primaryFadeIn = (float)Math.Max(1 - absOffset, 0);

        // 没有淡入程度的控件以不透明度表示淡入程度
        if (!TrySetPartFadeIn(_primaryPart, primaryFadeIn))
            TrySetPartOpacity(_primaryPart, primaryFadeIn);
        if (!TrySetPartFadeIn(_secondaryPart, 0))
            TrySetPartOpacity(_secondaryPart, 0);
    }

    /// <summary>
    /// 创建部件控件。对部件控件的要求见 <see cref="ShowItemPreview"/>
    /// </summary>
    private Widget CreatePart((Type ViewType, IViewModel ViewModel) part)
    {
        if (
            Activator.CreateInstance(part.ViewType, part.ViewModel, UiServices)
            is not Widget content
        )
            throw new InvalidOperationException($"无法创建类型为 {part.ViewType} 的控件");
        content.HorizontalAlignment = HorizontalAlignment.Center;
        content.VerticalAlignment = VerticalAlignment.Center;
        return content;
    }

    /// <summary>
    /// 把条目内容显示到指定的预览位置：内容为图片时放显示该图片的 <see cref="FadableImage"/>，
    /// 内容为部件时放部件控件，内容为空时该位置不放控件。
    /// 该位置原有的控件先被移除并释放
    /// </summary>
    /// <param name="part">该位置现有的控件，没有时为空</param>
    /// <remarks>
    /// 内容为部件时，内容为 (控件类型, 要显示的数据)，创建出的控件须满足：
    /// 构造函数为 (数据, IUiServices)；在构造函数中构建子控件；
    /// 订阅了数据的控件实现 IDisposable，在 Dispose 中取消订阅
    /// </remarks>
    private void ShowItemPreview(
        OneOf<IFadableImage, (Type ViewType, IViewModel ViewModel)>? preview,
        ref Widget? part
    )
    {
        // 检查是否已有部件，若已有则先移除
        if (part is { } previous)
        {
            _scrollViewer.PreviewPanel.Widgets.Remove(previous);
            if (previous is IDisposable disposable)
                disposable.Dispose();
            part = null;
        }

        if (preview is null)
            return;

        var content = preview.Value.Match(
            image => new FadableImage()
            {
                Renderable = image,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            part => CreatePart(part)
        );
        _scrollViewer.PreviewPanel.Widgets.Add(content);
        part = content;

        // 新控件的显示效果立即与当前滚动位置对应
        UpdatePartEffect();
    }

    /// <summary>
    /// 取主条目预览控件。进入过渡时主条目内容必须是图片，否则抛出异常
    /// </summary>
    private FadableImage GetPrimaryPartAsImage() =>
        _primaryPart is FadableImage image
            ? image
            : throw new InvalidOperationException("过渡要求主条目内容为图片");

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IMenuLikeViewModel.PrimaryItemBackground))
            _primaryBackground.Texture = ViewModel.PrimaryItemBackground;
        else if (e.PropertyName == nameof(IMenuLikeViewModel.SecondaryItemBackground))
            _secondaryBackground.Texture = ViewModel.SecondaryItemBackground;
        else if (e.PropertyName == nameof(IMenuLikeViewModel.PrimaryItemPreview))
            ShowItemPreview(ViewModel.PrimaryItemPreview, ref _primaryPart);
        else if (e.PropertyName == nameof(IMenuLikeViewModel.SecondaryItemPreview))
            ShowItemPreview(ViewModel.SecondaryItemPreview, ref _secondaryPart);
        else if (e.PropertyName == nameof(IMenuLikeViewModel.Items))
        {
            _scrollViewer.Widgets.Clear();
            foreach (var name in ViewModel.Items)
                _scrollViewer.Widgets.Add(GenerateLabel(name));
            ViewModel.Items.CollectionChanged += ViewModelItemsOnCollectionChanged;
        }
        else if (e.PropertyName == nameof(IMenuLikeViewModel.BackwardCommand))
        {
            _backwardButton.Visible = _backwardButton.Enabled =
                ViewModel.BackwardCommand is not null;
        }
    }

    void IQueryAttributable.ApplyQueryAttributes(IReadOnlyDictionary<string, object> query)
    {
        if (query.TryGetValue("reveal", out var reveal) && reveal is int index)
        {
            // reveal 聚焦在本界面激活后应用, 暂存该索引
            _pendingRevealIndex = index;
        }
    }

    // private void ViewModelOnNavigateIn(object? sender, IViewModel e)
    // {
    //     if (e is LevelsViewModel levelsViewModel)
    //     {
    //         Game.ScreenManager.ActiveScreen = new ChapterTransitionScreen(
    //             this,
    //             new MenuLikeScreen(levelsViewModel, _primaryBackground, Game),
    //             _primaryBackground,
    //             Game
    //         );
    //     }
    //     else if (e is LevelPlayViewModel levelPlayViewModel)
    //     {
    //         Game.ScreenManager.ActiveScreen = new GamePlayTransitionScreen(
    //             this,
    //             // TODO: 修复选择共享的背景的逻辑
    //             new LevelPlayScreen(levelPlayViewModel, _pageBackground, Game),
    //             Game,
    //             TimeSpan.FromSeconds(1)
    //         );
    //     }
    //     else
    //         throw new NotImplementedException();
    // }

    private void ViewModelItemsOnCollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs e
    )
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                _scrollViewer.Widgets.Insert(
                    e.NewStartingIndex,
                    GenerateLabel((string)e.NewItems?[0]!)
                );
                break;
            case NotifyCollectionChangedAction.Remove:
                _scrollViewer.Widgets.RemoveAt(e.OldStartingIndex);
                break;
            case NotifyCollectionChangedAction.Replace:
                _scrollViewer.Widgets[e.NewStartingIndex] = GenerateLabel((string)e.NewItems?[0]!);
                break;
            case NotifyCollectionChangedAction.Move:
                _scrollViewer.Widgets.Move(e.OldStartingIndex, e.NewStartingIndex);
                break;
            case NotifyCollectionChangedAction.Reset:
                _scrollViewer.Widgets.Clear();
                foreach (var name in ViewModel.Items)
                    _scrollViewer.Widgets.Add(GenerateLabel(name));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(e));
        }
    }

    private float ResolveBackgroundSpacing(BackgroundScrolling scrolling, float scale) =>
        scrolling.Spacing.Match(
            // 绝对间距直接定义在纹理像素空间
            abs => abs.TextureAnchorPerPosition,
            // 相对间距工作在 UI 坐标下，先在屏幕像素下计算，再换算为纹理像素
            rel =>
                (rel.Multiplier ?? _defaultMultiplier)
                * _scrollViewer.ItemSpacing
                * DisplayMetrics.GetDrawScale(
                    UiServices.ScreenManager.WindowSize,
                    UiServices.UiScale
                )
                / scale
        );

    private float ResolveBackgroundTextureAnchor(
        BackgroundScrolling scrolling,
        float scale,
        float position
    ) =>
        scrolling.TextureAnchor
        + (position - scrolling.Position) * ResolveBackgroundSpacing(scrolling, scale);

    private void ScrollViewerOnScrolled(object? sender, float delta)
    {
        var focus = _scrollViewer.Focus;
        if (double.IsNaN(focus.NormalizedOffset))
            return;

        var scrolling = ViewModel.BackgroundScrolling;
        var position = focus.Index + (float)focus.NormalizedOffset / 2;
        var backgroundScale = _pageBackground.LastRenderScale;
        _pageBackground.TextureAnchor = scrolling.Spacing.Match(
            // 绝对间距按当前位置计算，避免增量累加产生数值漂移
            abs => ResolveBackgroundTextureAnchor(scrolling, backgroundScale, position),
            // 相对间距按本次位置变化增量更新；窗口尺寸变化时不触发 Scrolled，锚点保持不变
            rel =>
                _pageBackground.TextureAnchor
                + delta
                    / _scrollViewer.ItemSpacing
                    * ResolveBackgroundSpacing(scrolling, backgroundScale)
        );

        var absOffset = Math.Abs(focus.NormalizedOffset);
        var primaryOnly =
            focus.NormalizedOffset == 0
            || (focus.Index == 0 && focus.NormalizedOffset < 0)
            || (focus.Index == _scrollViewer.Widgets.Count - 1 && focus.NormalizedOffset > 0);

        // 先更新条目索引，使下方读取的背景纹理与当前位移对应
        ViewModel.PrimaryItemIndex = focus.Index;
        ViewModel.SecondaryItemIndex = primaryOnly
            ? null
            : focus.Index + Math.Sign(focus.NormalizedOffset);

        UpdatePartEffect();

        UpdateBackgroundOpacities();
    }

    private void UpdateBackgroundOpacities()
    {
        var focus = _scrollViewer.Focus;
        var absOffset = double.IsNaN(focus.NormalizedOffset) ? 0 : Math.Abs(focus.NormalizedOffset);

        // 先按滚动偏移算出各层自身不透明度：主条目背景随偏移淡出，次条目背景在无主条目时淡入
        // 永远保持 secondary 背景在下
        float primaryOpacity;
        float secondaryOpacity;
        if (_primaryBackground.Texture is not null)
        {
            primaryOpacity = (float)Math.Max(1 - absOffset / 2, 0);
            secondaryOpacity = _secondaryBackground.Texture is null ? 0 : 1;
        }
        else
        {
            primaryOpacity = 0;
            secondaryOpacity = _secondaryBackground.Texture is null
                ? 0
                : (float)Math.Max(absOffset / 2, 0);
        }

        // 再叠加整体背景透明度 _commonBackgroundAlpha：
        // 从上向下逐层计算倍率，使逐层 AlphaBlend 的结果等同于整组背景按 _commonBackgroundAlpha 淡入淡出。
        // 设上方各层的总透射率为 T，则该层倍率为 α*T / (1 - α*(1-T))；
        // 分母为 0 表示该层已被上层完全遮住，倍率取 0。
        var primaryTransmittance = 1 - primaryOpacity;
        var belowPrimaryTransmittance = primaryTransmittance * (1 - secondaryOpacity);
        var primaryMultiplier = _commonBackgroundAlpha;
        var secondaryDenominator = 1 - _commonBackgroundAlpha * (1 - primaryTransmittance);
        var secondaryMultiplier =
            secondaryDenominator == 0
                ? 0
                : _commonBackgroundAlpha * primaryTransmittance / secondaryDenominator;
        var pageDenominator = 1 - _commonBackgroundAlpha * (1 - belowPrimaryTransmittance);
        var pageMultiplier =
            pageDenominator == 0
                ? 0
                : _commonBackgroundAlpha * belowPrimaryTransmittance / pageDenominator;

        _pageBackground.Opacity = pageMultiplier;
        _secondaryBackground.Opacity = secondaryOpacity * secondaryMultiplier;
        _primaryBackground.Opacity = primaryOpacity * primaryMultiplier;
    }

    private void ScrollViewerOnConfirmed(object? sender, int idx)
    {
        ViewModel.SelectItemCommand.Execute(idx);
    }

    private void OnBackwardButtonClicked(object? sender, EventArgs e)
    {
        ViewModel.BackwardCommand!.Execute(null);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        _scrollViewer.Update(gameTime);

        // 主、次背景的锚点跟着页面背景的实际位置走，距离为条目与当前位置的间距
        var focus = _scrollViewer.Focus;
        if (!double.IsNaN(focus.NormalizedOffset))
        {
            var position = focus.Index + (float)focus.NormalizedOffset / 2;
            if (ViewModel.PrimaryItemBackgroundTextureAnchor is { } primaryTextureAnchor)
            {
                SyncItemBackground(
                    _primaryBackground,
                    ViewModel.PrimaryItemIndex,
                    primaryTextureAnchor,
                    position
                );
            }
            if (
                ViewModel.SecondaryItemIndex is { } secondaryIndex
                && ViewModel.SecondaryItemBackgroundTextureAnchor is { } secondaryTextureAnchor
            )
            {
                SyncItemBackground(
                    _secondaryBackground,
                    secondaryIndex,
                    secondaryTextureAnchor,
                    position
                );
            }
        }
    }

    public override void OnWindowSizeChanged(Point size)
    {
        base.OnWindowSizeChanged(size);
        _desktop.ApplyUiScale(size, UiServices.UiScale);
        _desktop.UpdateLayout();
    }

    protected override void OnUiScaleChanged(float uiScale)
    {
        base.OnUiScaleChanged(uiScale);
        _desktop.ApplyUiScale(UiServices.ScreenManager.WindowSize, uiScale);
        _desktop.UpdateLayout();
    }

    public override void OnActivated()
    {
        base.OnActivated();

        _desktop.RefreshInputSnapshot();

        ApplyPendingReveal();
    }

    private void ApplyPendingReveal()
    {
        if (_pendingRevealIndex is not int index)
            return;
        _pendingRevealIndex = null;

        // 聚焦到目标条目
        if (_scrollViewer.Widgets.Count > 0)
            _scrollViewer.TargetIndex = Math.Clamp(index, 0, _scrollViewer.Widgets.Count - 1);
    }

    /// <summary>
    /// 让条目背景跟随页面背景。
    /// 将条目背景纹理锚点锁在条目声明的值，视口目标点取页面背景的视口锚点 + (条目索引 − 小数位置) × 每位置间距
    /// </summary>
    /// <param name="background">待同步的条目背景组件</param>
    /// <param name="index">条目索引</param>
    /// <param name="textureAnchor">条目声明的纹理锚点，以纹理像素计</param>
    /// <param name="position">查看器当前的小数位置，决定该条目锚点相对页面背景锚点的距离</param>
    private void SyncItemBackground(
        HorizontalScrollingBackground background,
        int index,
        float textureAnchor,
        float position
    )
    {
        var scale = _pageBackground.LastRenderScale;
        var viewportSpacing =
            ResolveBackgroundSpacing(ViewModel.BackgroundScrolling, scale) * scale;

        background.TextureAnchor = textureAnchor;
        background.TargetAnchorInViewport =
            _pageBackground.ActualAnchorInViewport + (index - position) * viewportSpacing;
    }

    public override void Draw(GameTime gameTime)
    {
        _pageBackground.Draw(gameTime);
        _secondaryBackground.Draw(gameTime);
        _primaryBackground.Draw(gameTime);
        _desktop.Render();

        // 叠加曝光
        if (_exposureSpriteBatch is not null)
        {
            Debug.Assert(_exposureWhiteBase is not null);
            var exposureFadeSpeed =
                _scrollViewer.Focus.Index == ViewModel.InitializeIndex
                    ? _exposureFadeSpeedSlow
                    : _exposureFadeSpeedFast;
            _exposure -= exposureFadeSpeed * (float)gameTime.ElapsedGameTime.TotalSeconds;
            var halfLife = MathF.Sqrt(
                MathF.Pow(UiServices.GraphicsDevice.PresentationParameters.BackBufferWidth, 2)
                    + MathF.Pow(
                        UiServices.GraphicsDevice.PresentationParameters.BackBufferHeight,
                        2
                    )
            );

            _exposureSpriteBatch.Begin(blendState: BlendState.Additive);
            _exposureSpriteBatch.Draw(
                _exposureWhiteBase,
                new Rectangle(
                    0,
                    0,
                    UiServices.GraphicsDevice.PresentationParameters.BackBufferWidth,
                    UiServices.GraphicsDevice.PresentationParameters.BackBufferHeight
                ),
                Color.White * (_exposure * _desktop.Opacity)
            );
            _exposureSpriteBatch.End();

            if (_exposure <= 0)
            {
                _exposureSpriteBatch.Dispose();
                _exposureSpriteBatch = null;
                _exposureWhiteBase.Dispose();
                _exposureWhiteBase = null;
            }
        }
    }

    #region GamePlayTransitionSourceState

    void IVisualConfigurable<GamePlayTransitionSourceState>.EnterConfigurationMode()
    {
        // 将预览内容交给悬浮预览控件
        _floatingPreview = new FadableImage()
        {
            Renderable = GetPrimaryPartAsImage().Renderable,
            FadeIn = 1,
        };
        _rootPanel.Widgets.Add(_floatingPreview);

        // 关闭嵌入的自带控件的渲染
        TrySetPartOpacity(_primaryPart, 0);
        TrySetPartOpacity(_secondaryPart, 0);

        // 关闭背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Manual;

        _desktop.RefreshInputSnapshot();
    }

    void IVisualConfigurable<GamePlayTransitionSourceState>.ExitConfigurationMode()
    {
        // 恢复背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Auto;

        // 开启嵌入的自带控件的渲染
        TrySetPartOpacity(_primaryPart, 1);
        TrySetPartOpacity(_secondaryPart, 1);

        // 移除悬浮预览控件
        _rootPanel.Widgets.Remove(_floatingPreview);
        _floatingPreview = null;
    }

    GamePlayTransitionSourceState IVisualConfigurable<GamePlayTransitionSourceState>.GetDefaultVisualState()
    {
        var sourcePreviewLocation = GetPrimaryPartAsImage().GetRoundedActualBoundsInDesktop();
        return new GamePlayTransitionSourceState(
            sourcePreviewLocation,
            _pageBackground.TextureAnchor,
            _pageBackground.TargetAnchorInViewport
        );
    }

    void IVisualConfigurable<GamePlayTransitionSourceState>.ApplyVisualState(
        GamePlayTransitionSourceState state
    )
    {
        // 设置悬浮视图控件的位置
        _floatingPreview!.Left = state.WorldPreviewRegion.Left;
        _floatingPreview!.Top = state.WorldPreviewRegion.Top;
        _floatingPreview!.Width = state.WorldPreviewRegion.Width;
        _floatingPreview!.Height = state.WorldPreviewRegion.Height;

        // 渐出时, 以背景预览位置为准
        _pageBackground.TextureAnchor = state.BackgroundTextureAnchor;
        _pageBackground.TargetAnchorInViewport = state.BackgroundAnchorInViewport;
    }

    #endregion

    #region ChapterTransitionSourceState

    void IVisualConfigurable<ChapterTransitionSourceState>.EnterConfigurationMode()
    {
        // 关闭第二预览
        TrySetPartOpacity(_secondaryPart, 0);

        // 关闭背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Manual;

        _desktop.RefreshInputSnapshot();
    }

    ChapterTransitionSourceState? IVisualConfigurable<ChapterTransitionSourceState>.GetDefaultVisualState()
    {
        return new ChapterTransitionSourceState(1, _commonBackgroundAlpha, _desktop.Opacity);
    }

    void IVisualConfigurable<ChapterTransitionSourceState>.ExitConfigurationMode()
    {
        // 恢复背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Auto;

        // 恢复第二预览
        TrySetPartOpacity(_secondaryPart, 1);

        // 恢复透明度
        _commonBackgroundAlpha = 1;
        UpdateBackgroundOpacities();
        _desktop.Opacity = 1;
    }

    void IVisualConfigurable<ChapterTransitionSourceState>.ApplyVisualState(
        ChapterTransitionSourceState state
    )
    {
        GetPrimaryPartAsImage().Scale = new(state.PreviewScaling);
        _commonBackgroundAlpha = state.BackgroundOpacity;
        UpdateBackgroundOpacities();
        _desktop.Opacity = state.ForegroundOpacity;
    }

    #endregion

    #region ChapterTransitionTargetState

    void IVisualConfigurable<ChapterTransitionTargetState>.EnterConfigurationMode()
    {
        // 关闭第二预览
        TrySetPartOpacity(_secondaryPart, 0);

        // 关闭背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Manual;

        _desktop.RefreshInputSnapshot();
    }

    ChapterTransitionTargetState? IVisualConfigurable<ChapterTransitionTargetState>.GetDefaultVisualState()
    {
        return new ChapterTransitionTargetState(1, _commonBackgroundAlpha, _desktop.Opacity);
    }

    void IVisualConfigurable<ChapterTransitionTargetState>.ExitConfigurationMode()
    {
        // 恢复背景控制
        _pageBackground.ControlMode = ScrollingBackgroundControlMode.Auto;

        // 恢复第二预览
        TrySetPartOpacity(_secondaryPart, 1);

        // 恢复透明度
        _commonBackgroundAlpha = 1;
        UpdateBackgroundOpacities();
        _desktop.Opacity = 1;
    }

    void IVisualConfigurable<ChapterTransitionTargetState>.ApplyVisualState(
        ChapterTransitionTargetState state
    )
    {
        if (!TrySetPartFadeIn(_primaryPart, state.PreviewCustomFadeIn))
            TrySetPartOpacity(_primaryPart, state.PreviewCustomFadeIn);
        _commonBackgroundAlpha = state.BackgroundOpacity;
        UpdateBackgroundOpacities();
        _desktop.Opacity = state.ForegroundOpacity;
    }

    #endregion
}
