using System.ComponentModel;
using Microsoft.Xna.Framework;
using Nine.Screens;
using OpenSolarMax.Game.Screens.ViewModels;
using OpenSolarMax.Game.UserData;

namespace OpenSolarMax.Game.Screens.Views;

internal abstract class ViewBase<T> : IScreen
    where T : IViewModel
{
    public IUiServices UiServices { get; }

    public T ViewModel { get; }

    protected ViewBase(T viewModel, IUiServices uiServices)
    {
        ViewModel = viewModel;
        UiServices = uiServices;
        uiServices.UserData.Settings.PropertyChanged += SettingsOnPropertyChanged;
    }

    public virtual void OnActivated()
    {
        ViewModel.OnActivated();
    }

    public virtual void OnDeactivated()
    {
        ViewModel.OnDeactivated();
    }

    public virtual void OnWindowLostFocus() { }

    public virtual void OnWindowGotFocus() { }

    public virtual void OnWindowSizeChanged(Point size) { }

    /// <summary>
    /// 当前的界面缩放倍率，由用户设置中的界面尺寸档位换算得到
    /// </summary>
    protected float UiScale => UiServices.UserData.Settings.UiScale.GetScale();

    protected virtual void OnUiScaleChanged(float uiScale) { }

    public virtual void Update(GameTime gameTime)
    {
        ViewModel.Update(gameTime);
    }

    public abstract void Draw(GameTime gameTime);

    public virtual void Dispose()
    {
        UiServices.UserData.Settings.PropertyChanged -= SettingsOnPropertyChanged;
        ViewModel.Dispose();
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IUserSettingsService.UiScale))
            OnUiScaleChanged(UiScale);
    }
}
