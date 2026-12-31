using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FontStashSharp;
using FontStashSharp.RichText;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Nine.Animations;
using OneOf;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Screens.Pages;
using OpenSolarMax.Game.Screens.Parts;
using OpenSolarMax.Game.Screens.Transitions;
using OpenSolarMax.Game.Sessions;
using OpenSolarMax.Game.UI;
using OpenSolarMax.Game.UserData.Progress;

namespace OpenSolarMax.Game.Screens.ViewModels;

internal record PreviewableLevelMod(
    LevelModInfo Info,
    IFadableImage Preview,
    Texture2D? Background
);

internal partial class MainMenuViewModel : ViewModelBase, IMenuLikeViewModel, IViewModel
{
    #region Models

    private readonly List<
        OneOf<IFadableImage, (Type ViewType, IViewModel ViewModel)>
    > _builtinPreviews = [];

    /// <summary>
    /// 设置条目的背景：盖住整个视口的半透明黑色
    /// </summary>
    private static Texture2D CreateShade()
    {
        var shade = new Texture2D(MyraEnvironment.GraphicsDevice, 16, 9);
        shade.SetData(Enumerable.Repeat(new Color(0, 0, 0, 192), 16 * 9).ToArray());
        return shade;
    }

    /// <summary>
    /// 内置条目的背景，与 <see cref="_builtinPreviews"/> 逐项对应；没有背景的条目为空
    /// </summary>
    private readonly List<Texture2D?> _builtinBackgrounds = [];

    private readonly List<PreviewableLevelMod> _levelMods;

    private readonly GameSession _gameSession;

    #endregion

    [ObservableProperty]
    private ObservableCollection<string> _items;

    [ObservableProperty]
    private Texture2D _pageBackground;

    private readonly Texture2D _settingsShade;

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

    public float? PrimaryItemBackgroundTextureAnchor { get; private set; }

    public float? SecondaryItemBackgroundTextureAnchor { get; private set; }

    public BackgroundScrolling BackgroundScrolling { get; }

    // 主菜单界面没有回退命令
    public ICommand? BackwardCommand => null;

    public int InitializeIndex { get; }

    public MainMenuViewModel(
        List<PreviewableLevelMod> levelMods,
        GameSession gameSession,
        IUiServices uiServices
    )
        : base(uiServices)
    {
        _levelMods = levelMods;
        _gameSession = gameSession;

        _items = ["Editor", "Mods", "Settings", "OS", .. _levelMods.Select(m => m.Info.ShortName)];

        _selectItemCommand = new RelayCommand<int>(OnSelectItem);
        _pageBackground = uiServices.Assets.Load<Texture2D>(Content.Background_png);
        _settingsShade = CreateShade();

        // 加载内置条目（编辑器、模组、设置、OS）的内容

        _builtinPreviews.Add(
            new FadableRichText(
                new RichTextLayout()
                {
                    Text = "E  D  I  T  O  R",
                    Font = uiServices
                        .Assets.Load<FontSystem>(Content.Fonts.Downlink_gav1_ttf)
                        .GetFont(80),
                }
            )
        );
        _builtinBackgrounds.Add(null);

        _builtinPreviews.Add(
            new FadableRichText(
                new RichTextLayout()
                {
                    Text = "M  O  D  S",
                    Font = uiServices
                        .Assets.Load<FontSystem>(Content.Fonts.Downlink_gav1_ttf)
                        .GetFont(80),
                }
            )
        );
        _builtinBackgrounds.Add(null);

        _builtinPreviews.Add((typeof(SettingsPart), new SettingsPartViewModel(uiServices)));
        _builtinBackgrounds.Add(_settingsShade);

        _builtinPreviews.Add(
            new FadableRichText(
                new RichTextLayout()
                {
                    Text = "O  P  E  N    S  O  L  A  R  M  A  X",
                    Font = uiServices
                        .Assets.Load<FontSystem>(Content.Fonts.Downlink_gav1_ttf)
                        .GetFont(80),
                },
                new Smooth()
            )
        );
        _builtinBackgrounds.Add(null);

        // 移动到默认位置
        InitializeIndex = _builtinPreviews.Count - 1;
        _primaryItemIndex = _builtinPreviews.Count - 1;
        _primaryItemPreview = _builtinPreviews[^1];
        _primaryItemBackground = null;
        _secondaryItemIndex = null;
        _secondaryItemPreview = null;
        _secondaryItemBackground = null;

        // 页面背景在「OS」条目上对齐背景图的 960 处，每过一个条目按两个条目间距左移
        BackgroundScrolling = new BackgroundScrolling(InitializeIndex, 960, new RelativeSpacing(2));
    }

    partial void OnPrimaryItemIndexChanged(int index)
    {
        if (index < _builtinPreviews.Count)
        {
            PrimaryItemPreview = _builtinPreviews[index];
            PrimaryItemBackground = _builtinBackgrounds[index];
            PrimaryItemBackgroundTextureAnchor = _builtinBackgrounds[index] is null ? null : 0;
        }
        else
        {
            index -= _builtinPreviews.Count;
            PrimaryItemPreview = OneOf<IFadableImage, (Type ViewType, IViewModel ViewModel)>.FromT0(
                _levelMods[index].Preview
            );
            PrimaryItemBackground = _levelMods[index].Background;
            PrimaryItemBackgroundTextureAnchor = _levelMods[index].Background is null
                ? null
                : BackgroundTextureAnchorOf(_levelMods[index].Info);
        }
    }

    partial void OnSecondaryItemIndexChanged(int? nullableIndex)
    {
        if (nullableIndex is int index)
        {
            if (index < _builtinPreviews.Count)
            {
                SecondaryItemPreview = _builtinPreviews[index];
                SecondaryItemBackground = _builtinBackgrounds[index];
                SecondaryItemBackgroundTextureAnchor = _builtinBackgrounds[index] is null
                    ? null
                    : 0;
            }
            else
            {
                index -= _builtinPreviews.Count;
                SecondaryItemPreview = OneOf<
                    IFadableImage,
                    (Type ViewType, IViewModel ViewModel)
                >.FromT0(_levelMods[index].Preview);
                SecondaryItemBackground = _levelMods[index].Background;
                SecondaryItemBackgroundTextureAnchor = _levelMods[index].Background is null
                    ? null
                    : BackgroundTextureAnchorOf(_levelMods[index].Info);
            }
        }
        else
        {
            SecondaryItemPreview = null;
            SecondaryItemBackground = null;
            SecondaryItemBackgroundTextureAnchor = null;
        }
    }

    public override void OnActivated()
    {
        // 暂无主界面音乐。回到主界面时淡出到静音
        UiServices.Music.Stop(TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// 模组背景的纹理锚点：取模组声明的第一关对应的纹理锚点
    /// </summary>
    private static float BackgroundTextureAnchorOf(LevelModInfo info) =>
        info.BackgroundScrolling.TextureAnchor;

    /// <summary>
    /// 按照玩家游玩进度，自动选择目标关卡：
    /// 从上次游玩的关卡开始，选择它及其后第一个未通关的关卡；没有则停留在上次游玩的关卡
    /// </summary>
    private static int FindInitializeIndex(LevelMod levelMod, IModProgressCollection progress)
    {
        var levels = levelMod.Levels;
        var modProgress = progress[levelMod.Info.FullName];
        var clearedLevels = modProgress.ClearedLevels;
        var lastPlayedIndex = -1;
        if (modProgress.LastPlayedLevel is { } lastPlayedLevel)
        {
            for (var i = 0; i < levels.Count; i++)
            {
                if (levels[i].Name == lastPlayedLevel)
                {
                    lastPlayedIndex = i;
                    break;
                }
            }
        }

        if (lastPlayedIndex < 0)
            return 0;

        for (var i = lastPlayedIndex; i < levels.Count; i++)
        {
            if (!clearedLevels.Contains(levels[i].Name))
                return i;
        }

        return lastPlayedIndex;
    }

    private void OnSelectItem(int idx)
    {
        // 避免在正在过渡时触发过渡
        if (UiServices.ScreenManager.Transitioning)
            return;

        if (idx < _builtinPreviews.Count)
            return;
        var levelModIndex = idx - _builtinPreviews.Count;
        var levelMod = _levelMods[levelModIndex];
        var loadedLevelMod = LevelMod.LoadFrom(levelMod.Info);
        // 查找进入选关界面时默认所在的关卡
        var initializeIndex = FindInitializeIndex(
            loadedLevelMod,
            UiServices.UserData.LevelProgress.Mods
        );
        // 计算上述关卡对应的背景偏移：
        // 绝对间距按配置外推；相对间距继承主菜单模组条目的背景锚点
        var targetScrolling = loadedLevelMod.Info.BackgroundScrolling;
        var targetBackgroundTextureAnchor = targetScrolling.Spacing.Match(
            absolute =>
                targetScrolling.TextureAnchor
                + (initializeIndex - targetScrolling.Position) * absolute.TextureAnchorPerPosition,
            relative => targetScrolling.TextureAnchor
        );
        // 异步加载选关界面
        var contextLoadTask = Task<object?>.Factory.StartNew(
            () => Load(levelMod, _gameSession, loadedLevelMod, initializeIndex),
            CancellationToken.None,
            TaskCreationOptions.None,
            UiServices.BackgroundScheduler
        );
        UiServices.ScreenManager.Forward2(
            typeof(ChapterPage),
            contextLoadTask,
            typeof(ChapterTransitionScreen),
            new ChapterTransitionContext(levelMod.Background!, targetBackgroundTextureAnchor)
        );
    }

    private class Smooth : ICurve<float>
    {
        public float Evaluate(float x) => 1 - (x - 1) * (x - 1);
    }

    private static ChapterPageContext Load(
        PreviewableLevelMod previewableLevelMod,
        GameSession gameSession,
        LevelMod levelMod,
        int initializeIndex
    )
    {
        var modSessionHandle = gameSession.LoadMod(levelMod);
        var modSession = modSessionHandle.Value;
        var levelPreviews = levelMod
            .Levels.Select(entry => (Info: entry, Preview: modSession.LoadLevelPreview(entry)))
            .ToList();
        return new ChapterPageContext(
            modSessionHandle,
            levelPreviews,
            previewableLevelMod.Background!,
            modSession.Music,
            initializeIndex
        );
    }
}
