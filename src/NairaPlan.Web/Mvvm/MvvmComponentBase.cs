using System.ComponentModel;
using Microsoft.AspNetCore.Components;

namespace NairaPlan.Web.Mvvm;

/// <summary>
/// Strict MVVM base component subscribing to <typeparamref name="TViewModel"/> property changes
/// and unsubscribing cleanly on disposal.
/// </summary>
public abstract class MvvmComponentBase<TViewModel> : ComponentBase, IDisposable
    where TViewModel : INotifyPropertyChanged
{
    private bool _isDisposed;

    [Inject]
    protected TViewModel ViewModel { get; set; } = default!;

    protected override void OnInitialized()
    {
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        base.OnInitialized();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isDisposed)
        {
            return;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_isDisposed)
        {
            return;
        }

        if (disposing && ViewModel is not null)
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _isDisposed = true;
    }
}
