using System.ComponentModel;
using System.Diagnostics;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Nine.Screens;
using OpenSolarMax.Game.Screens.ViewModels;
using OpenSolarMax.Game.UI;

namespace OpenSolarMax.Game.Screens.Views;

internal class InitializationView : ViewBase<InitializationViewModel>
{
    private const int _textSize = 80;
    private const string _logoText = "O  P  E  N    S  O  L  A  R  M  A  X";
    private static readonly Color _gray = new(0, 0, 0, 0x55);
    private static readonly Color _lightGray = new(0, 0, 0, 0x11);

    private readonly Desktop _desktop;

    private readonly Label _logoLabel;
    private readonly HorizontalProgressBar _progressBar;

    public InitializationView(InitializationViewModel viewModel, IUiServices uiServices)
        : base(viewModel, uiServices)
    {
        // 构建 UI

        var font = uiServices
            .Assets.Load<FontSystem>(Content.Fonts.Downlink_gav1_ttf)
            .GetFont(_textSize);

        _logoLabel = new Label()
        {
            Text = _logoText,
            TextColor = _gray,
            Font = font,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, _textSize / 2),
        };
        _progressBar = new HorizontalProgressBar()
        {
            Minimum = 0,
            Maximum = 1,
            Value = viewModel.Progress,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = _textSize / 8,
            Background = new SolidBrush(_lightGray),
            Filler = new SolidBrush(_gray),
        };
        var stack = new VerticalStackPanel()
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        stack.Widgets.Add(_logoLabel);
        stack.Widgets.Add(_progressBar);

        var panel = new Panel();
        panel.Widgets.Add(stack);

        _desktop = new Desktop();
        _desktop.ApplyUiScale(UiServices.ScreenManager.WindowSize, UiServices.UiScale);
        _desktop.Root = panel;

        // 监听属性

        ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Debug.Assert(ReferenceEquals(sender, ViewModel));
        if (e.PropertyName == nameof(InitializationViewModel.Progress))
            _progressBar.Value = ViewModel.Progress;
    }

    public override void OnActivated()
    {
        _desktop.RefreshInputSnapshot();

        ViewModel.StartLoadingCommand.Execute(null);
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

    public override void Draw(GameTime gameTime)
    {
        UiServices.GraphicsDevice.Clear(Color.White);
        _desktop.Render();
    }
}
