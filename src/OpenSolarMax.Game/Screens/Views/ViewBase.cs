using Microsoft.Xna.Framework;
using Nine.Screens;
using OpenSolarMax.Game.Screens.ViewModels;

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
        uiServices.UiScaleChanged += HandleUiScaleChanged;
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

    protected virtual void OnUiScaleChanged(float uiScale) { }

    public virtual void Update(GameTime gameTime)
    {
        ViewModel.Update(gameTime);
    }

    public abstract void Draw(GameTime gameTime);

    public virtual void Dispose()
    {
        UiServices.UiScaleChanged -= HandleUiScaleChanged;
        ViewModel.Dispose();
    }

    private void HandleUiScaleChanged(object? sender, EventArgs e) =>
        OnUiScaleChanged(UiServices.UiScale);
}
