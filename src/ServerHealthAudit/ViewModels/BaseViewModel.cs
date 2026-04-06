using CommunityToolkit.Mvvm.ComponentModel;

namespace ServerHealthAudit.ViewModels;

/// <summary>
/// Base class for all ViewModels. Inherits INPC from CommunityToolkit.
/// </summary>
public abstract partial class BaseViewModel : ObservableObject
{
    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private bool _isBusy;
}
