using System.Collections.ObjectModel;
using System.Windows.Input;
using BitFaster.Caching;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Assets;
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
    private IFadableImage _primaryItemPreview;

    [ObservableProperty]
    private Texture2D? _secondaryItemBackground;

    [ObservableProperty]
    private int? _secondaryItemIndex;

    [ObservableProperty]
    private IFadableImage? _secondaryItemPreview;

    [ObservableProperty]
    private ICommand _selectItemCommand;

    [ObservableProperty]
    private ICommand? _backwardCommand;

    public int InitializeIndex { get; }

    public float? PrimaryItemBackgroundTextureAnchor => PrimaryItemBackground is null ? null : 0;

    public float? SecondaryItemBackgroundTextureAnchor =>
        SecondaryItemBackground is null ? null : 0;

    public BackgroundScrolling BackgroundScrolling { get; }

    /// <summary>
    /// 按照玩家游玩进度，自动选择目标关卡：
    /// 从上次游玩的关卡开始，选择它及其后第一个未通关的关卡；没有则停留在上次游玩的关卡
    /// </summary>
    private static int FindInitializeIndex(
        IReadOnlyList<string> levelNames,
        string? lastPlayedLevel,
        ISet<string> clearedLevels
    )
    {
        var lastPlayedIndex = -1;
        if (lastPlayedLevel is not null)
        {
            for (var i = 0; i < levelNames.Count; i++)
            {
                if (levelNames[i] == lastPlayedLevel)
                {
                    lastPlayedIndex = i;
                    break;
                }
            }
        }

        if (lastPlayedIndex < 0)
            return 0;

        for (var i = lastPlayedIndex; i < levelNames.Count; i++)
        {
            if (!clearedLevels.Contains(levelNames[i]))
                return i;
        }

        return lastPlayedIndex;
    }

    public LevelsViewModel(
        Lifetime<ModSession> modSessionHandle,
        List<(LevelInfo Info, Lifetime<LevelSession> Preview)> levelPreviews,
        Texture2D background,
        SafeFmodEventDescription? themeMusic,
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
        BackgroundScrolling = modSessionHandle.Value.ModInfo.BackgroundScrolling;

        // 生成小字
        _items = [.. _loadedLevelPreviews.Select(p => p.Info.Name)];

        // 根据游玩记录自动选择关卡
        var progress = uiServices.UserData.LevelProgress.Mods[
            modSessionHandle.Value.ModInfo.FullName
        ];
        InitializeIndex = FindInitializeIndex(
            _items,
            progress.LastPlayedLevel,
            progress.ClearedLevels
        );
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
        SecondaryItemPreview = value is null
            ? null
            : new WorldRenderer(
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
        var session = _modSessionHandle.Value.LoadLevel(levelInfo);

        // 关卡声明了音乐就换成它；未声明则维持主题音乐
        _music = session.Music ?? _music;

        UiServices.ScreenManager.Forward(
            typeof(LevelPlayPage),
            new LevelPlayPageContext(
                session,
                PageBackground,
                _modSessionHandle.Value.ModInfo.FullName,
                levelInfo.Name,
                idx
            ),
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
