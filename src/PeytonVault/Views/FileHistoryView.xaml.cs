using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PeytonVault.Services;
using PeytonVault.ViewModels;
using Button = System.Windows.Controls.Button;
using UserControl = System.Windows.Controls.UserControl;

namespace PeytonVault.Views;

/// <summary>
/// Thin view wrapper forwarding TreeView selection, version preview loading, and OS preview handler lifecycle.
/// </summary>
public partial class FileHistoryView : UserControl
{
    private FileHistoryViewModel? _subscribedVm;
    private CancellationTokenSource? _previewCts;
    private string? _activePreviewPath;

    public FileHistoryView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        IsVisibleChanged += OnIsVisibleChanged;
        Unloaded += OnUnloaded;
        PreviewHandlerHost.PreviewFailed += OnOsPreviewHandlerFailed;
    }

    private void TreeView_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is FileHistoryViewModel vm)
        {
            vm.SelectedNode = e.NewValue as FileTreeNodeViewModel;
        }
    }

    private void VersionCard_OnMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (IsDescendantOfButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (DataContext is FileHistoryViewModel vm
            && sender is FrameworkElement element
            && element.DataContext is FileVersionItemViewModel item)
        {
            vm.PreviewedVersion = item;
        }
    }

    private static bool IsDescendantOfButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribedVm = e.NewValue as FileHistoryViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
            _ = RefreshPreviewAsync(_subscribedVm.PreviewFilePath);
        }
        else
        {
            ClearPreviewVisuals("Select any file on the left to preview images, text, or OS-supported documents.");
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileHistoryViewModel.PreviewFilePath) && _subscribedVm is not null)
        {
            _ = RefreshPreviewAsync(_subscribedVm.PreviewFilePath);
        }
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
        {
            _previewCts?.Cancel();
            PreviewHandlerHost.UnloadPreview();
            PreviewHandlerHost.Visibility = Visibility.Collapsed;
        }
        else if (_subscribedVm is not null)
        {
            _ = RefreshPreviewAsync(_subscribedVm.PreviewFilePath);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _previewCts?.Cancel();
        PreviewHandlerHost.UnloadPreview();
        PreviewHandlerHost.Visibility = Visibility.Collapsed;
    }

    private async Task RefreshPreviewAsync(string? filePath)
    {
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;
        _activePreviewPath = filePath;

        PreviewHandlerHost.UnloadPreview();
        PreviewHandlerHost.Visibility = Visibility.Collapsed;
        PreviewImageControl.Source = null;
        PreviewImageControl.Visibility = Visibility.Collapsed;
        PreviewTextScroll.Visibility = Visibility.Collapsed;
        PreviewTextBox.Text = string.Empty;

        if (string.IsNullOrWhiteSpace(filePath))
        {
            PreviewKindBadge.Text = "Idle";
            PreviewEmptyText.Text = "Select any file on the left to preview images, text, or OS-supported documents.";
            PreviewEmptyText.Visibility = Visibility.Visible;
            return;
        }

        if (!IsVisible)
        {
            return;
        }

        PreviewKindBadge.Text = "Loading...";
        PreviewEmptyText.Text = "Loading preview...";
        PreviewEmptyText.Visibility = Visibility.Visible;

        FilePreviewLoadResult result;
        try
        {
            result = await OsFilePreviewService.LoadPreviewAsync(filePath, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || !string.Equals(_activePreviewPath, filePath, StringComparison.Ordinal))
        {
            return;
        }

        switch (result.Kind)
        {
            case FilePreviewKind.Image:
            case FilePreviewKind.OsThumbnail:
                PreviewKindBadge.Text = result.StatusNote;
                PreviewImageControl.Source = result.Image;
                PreviewImageControl.Visibility = Visibility.Visible;
                PreviewEmptyText.Visibility = Visibility.Collapsed;
                break;

            case FilePreviewKind.Text:
                PreviewKindBadge.Text = result.StatusNote;
                PreviewTextBox.Text = result.TextContent ?? string.Empty;
                PreviewTextScroll.Visibility = Visibility.Visible;
                PreviewEmptyText.Visibility = Visibility.Collapsed;
                break;

            case FilePreviewKind.OsPreviewHandler:
                PreviewKindBadge.Text = result.StatusNote;
                PreviewEmptyText.Visibility = Visibility.Collapsed;
                PreviewHandlerHost.Visibility = Visibility.Visible;
                await Dispatcher.InvokeAsync(() =>
                {
                    if (!token.IsCancellationRequested && IsVisible && string.Equals(_activePreviewPath, filePath, StringComparison.Ordinal))
                    {
                        PreviewHandlerHost.LoadPreview(filePath, result.PreviewHandlerClsid);
                    }
                }, DispatcherPriority.Loaded);
                break;

            default:
                PreviewKindBadge.Text = "No OS preview";
                PreviewEmptyText.Text = string.IsNullOrWhiteSpace(result.StatusNote)
                    ? "Preview unavailable for this file type. Click 'View File' to open it."
                    : result.StatusNote;
                PreviewEmptyText.Visibility = Visibility.Visible;
                break;
        }
    }

    private async void OnOsPreviewHandlerFailed(object? sender, string failedPath)
    {
        if (!string.Equals(_activePreviewPath, failedPath, StringComparison.Ordinal))
        {
            return;
        }

        PreviewHandlerHost.Visibility = Visibility.Collapsed;
        var thumb = await Task.Run(() => OsFilePreviewService.TryGetShellThumbnail(failedPath, 640));

        if (!string.Equals(_activePreviewPath, failedPath, StringComparison.Ordinal))
        {
            return;
        }

        if (thumb is not null)
        {
            PreviewKindBadge.Text = "OS Shell Thumbnail";
            PreviewImageControl.Source = thumb;
            PreviewImageControl.Visibility = Visibility.Visible;
            PreviewEmptyText.Visibility = Visibility.Collapsed;
        }
        else
        {
            PreviewKindBadge.Text = "Preview unavailable";
            PreviewEmptyText.Text = "Installed OS preview handler could not render this file in-pane. Click 'View File' to open it directly.";
            PreviewEmptyText.Visibility = Visibility.Visible;
        }
    }

    private void ClearPreviewVisuals(string message)
    {
        _previewCts?.Cancel();
        PreviewHandlerHost.UnloadPreview();
        PreviewHandlerHost.Visibility = Visibility.Collapsed;
        PreviewImageControl.Source = null;
        PreviewImageControl.Visibility = Visibility.Collapsed;
        PreviewTextScroll.Visibility = Visibility.Collapsed;
        PreviewKindBadge.Text = "Idle";
        PreviewEmptyText.Text = message;
        PreviewEmptyText.Visibility = Visibility.Visible;
    }
}
