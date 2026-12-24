using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace GraphicsMemory.App.Pages;

/// <summary>A page that follows the live figures.</summary>
public abstract partial class StatePage : Page
{
    protected static AppState State => AppState.Current;
    protected StatePage() { Loaded += (_, _) => { State.Changed += Update; Update(); }; Unloaded += (_, _) => State.Changed -= Update; }
    void Update() { if (State.Figures is { } f) Show(f); }
    protected abstract void Show(Figures f);
    protected static Visibility If(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
}
