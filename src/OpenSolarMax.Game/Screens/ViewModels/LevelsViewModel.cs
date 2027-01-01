using System.Collections.ObjectModel;
using System.Windows.Input;
using BitFaster.Caching;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Assets;
using OneOf;
using OpenSolarMax.Game.Level;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Screens.Pages;
using OpenSolarMax.Game.Screens.Transitions;
using OpenSolarMax.Game.Sessions;
using OpenSolarMax.Game.UI;

namespace OpenSolarMax.Game.Screens.ViewModels;

internal partial class LevelsViewModel : ViewModelBase, IMenuLikeViewModel
{
    #region Models

    private readonly Lifetime<ModSession> _modSessionHandle;

    private readonly List<(LevelInfo Info, Lifetime<LevelSession> Preview)> _loadedLevelPreviews;

    /// <summary>
    /// 选关界面背景音乐。进入模组时是主题音乐，进入关卡后换成关卡音乐
    /// </summary>
    private SafeFmodEventDescription? _music;

    #endregion

    [ObservableProperty]
    private ObservableCollection<string> _items;

    [ObservableProperty]
    private Texture2D _pageBackground;

    [ObservableProperty]
    private Texture2D? _primaryItemBackground;

    [ObservableProperty]
    private int _primaryItemIndex;

    [ObservableProperty]
    private OneOf<IFadableImage, (Type ViewType, IViewModel ViewModel)> _primaryItemPreview;

    [ObservableProperty]
    private Texture2D? _secondaryItemBackground;

    [ObservableProperty]
    private int? _secondaryItemIndex;

    [ObservableProperty]
    private OneOf<IFadableImage, (Type ViewType, IViewModel ViewModel)>? _secondaryItemPreview;

    [ObservableProperty]
    private ICommand _selectItemCommand;

    [ObservableProperty]
    private ICommand? _backwardCommand;

    public int InitializeIndex { get; }

    public float? PrimaryItemBackgroundTextureAnchor => PrimaryItemBackground is null ? null : 0;

    public float? SecondaryItemBackgroundTextureAnchor =>
        SecondaryItemBackground is null ? null : 0;

    public BackgroundScrolling BackgroundScrolling { get; }

    public LevelsViewModel(
        Lifetime<ModSession> modSessionHandle,
        List<(LevelInfo Info, Lifetime<LevelSession> Preview)> levelPreviews,
        Texture2D background,
        SafeFmodEventDescription? themeMusic,
        int initializeIndex,
        IUiServices uiServices
    )
        : base(uiServices)
    {
        _selectItemCommand = new RelayCommand<int>(OnSelectItem);
        _backwardCommand = new RelayCommand(OnBackward);

        // 接受 Models 参数
        _modSessionHandle = modSessionHandle;
        _loadedLevelPreviews = levelPreviews;
        _pageBackground = background;
        _music = themeMusic;
        // 相对间距以进入时的初始焦点为基准位置，继承配置中的纹理锚点
        var scrolling = modSessionHandle.Value.ModInfo.BackgroundScrolling;
        BackgroundScrolling = scrolling.Spacing.Match(
            _ => scrolling,
            relative => new BackgroundScrolling(initializeIndex, scrolling.TextureAnchor, relative)
        );

        // 导航发起时已经确定初始焦点，目标页面直接复用
        _items = [.. _loadedLevelPreviews.Select(p => p.Info.Name)];
        InitializeIndex = initializeIndex;
        _primaryItemIndex = InitializeIndex;
        _primaryItemPreview = new WorldRenderer(
            _loadedLevelPreviews[InitializeIndex].Preview.Value.World,
            _loadedLevelPreviews[InitializeIndex].Preview.Value.RenderSystems,
            uiServices.GraphicsDevice
        );
        _primaryItemBackground = null;
        _secondaryItemIndex = null;
        _secondaryItemPreview = null;
        _secondaryItemBackground = null;
    }

    public event EventHandler<IViewModel>? NavigateIn;

    partial void OnPrimaryItemIndexChanged(int value)
    {
        PrimaryItemPreview = new WorldRenderer(
            _loadedLevelPreviews[value].Preview.Value.World,
            _loadedLevelPreviews[value].Preview.Value.RenderSystems,
            UiServices.GraphicsDevice
        );
    }

    partial void OnSecondaryItemIndexChanged(int? value)
    {
        if (value is null)
            SecondaryItemPreview = null;
        else
            SecondaryItemPreview = new WorldRenderer(
                _loadedLevelPreviews[value.Value].Preview.Value.World,
                _loadedLevelPreviews[value.Value].Preview.Value.RenderSystems,
                UiServices.GraphicsDevice
            );
    }

    private void OnSelectItem(int idx)
    {
        // 避免在正在过渡时触发过渡
        if (UiServices.ScreenManager.Transitioning)
            return;

        var levelInfo = _loadedLevelPreviews[idx].Info;
        var modSession = _modSessionHandle.Value;
        var session = modSession.LoadLevel(levelInfo);

        // 关卡声明了音乐就换成它；未声明则维持主题音乐
        _music = session.Music ?? _music;

        UiServices.ScreenManager.Forward(
            typeof(LevelPlayPage),
            new LevelPlayPageContext(session, modSession, levelInfo, PageBackground, idx),
            typeof(GamePlayTransitionScreen)
        );
    }

    private void OnBackward()
    {
        // 避免在正在过渡时触发过渡
        if (UiServices.ScreenManager.Transitioning)
            return;
        UiServices.ScreenManager.Backward();
    }

    public override void OnActivated()
    {
        if (_music is { } music)
            UiServices.Music.Play(music, TimeSpan.FromSeconds(1));
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
    }

    public override void Dispose()
    {
        // 先还预览再还模组；模组随缓存淘汰或最后一份 Lifetime 归还时释放
        foreach (var (_, preview) in _loadedLevelPreviews)
            preview.Dispose();
        _modSessionHandle.Dispose();
    }
}
