using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using PeytonVault.Mac.Services;
using PeytonVault.Mac.ViewModels;

namespace PeytonVault.Mac.Views;

public partial class FileHistoryView : UserControl
{
    private FileHistoryViewModel? _subscribedVm;
    private CancellationTokenSource? _previewCts;
    private Bitmap? _currentBitmap;
    private string? _activePreviewPath;

    private TextBlock? _previewKindBadge;
    private Image? _previewImageControl;
    private ScrollViewer? _previewTextScroll;
    private TextBox? _previewTextBox;
    private TextBlock? _previewEmptyText;

    public FileHistoryView()
    {
        AvaloniaXamlLoader.Load(this);
        _previewKindBadge = this.FindControl<TextBlock>("PreviewKindBadge");
        _previewImageControl = this.FindControl<Image>("PreviewImageControl");
        _previewTextScroll = this.FindControl<ScrollViewer>("PreviewTextScroll");
        _previewTextBox = this.FindControl<TextBox>("PreviewTextBox");
        _previewEmptyText = this.FindControl<TextBlock>("PreviewEmptyText");

        DataContextChanged += OnDataContextChanged;
        DetachedFromVisualTree += OnDetached;
    }

    public void VersionCard_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual v && v.FindAncestorOfType<Button>() is not null)
        {
            return;
        }

        if (DataContext is FileHistoryViewModel vm
            && sender is StyledElement element
            && element.DataContext is FileVersionItemViewModel item)
        {
            vm.PreviewedVersion = item;
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribedVm = DataContext as FileHistoryViewModel;

        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
            _ = RefreshPreviewAsync(_subscribedVm.PreviewFilePath);
        }
        else
        {
            ClearPreviewVisuals("Select any file on the left to preview images, text, or Quick Look items.");
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileHistoryViewModel.PreviewFilePath) && _subscribedVm is not null)
        {
            _ = RefreshPreviewAsync(_subscribedVm.PreviewFilePath);
        }
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        _previewCts?.Cancel();
        ClearPreviewBitmap();
    }

    private async Task RefreshPreviewAsync(string? filePath)
    {
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;
        _activePreviewPath = filePath;

        ClearPreviewBitmap();
        if (_previewImageControl is not null) _previewImageControl.IsVisible = false;
        if (_previewTextScroll is not null) _previewTextScroll.IsVisible = false;
        if (_previewTextBox is not null) _previewTextBox.Text = string.Empty;

        if (string.IsNullOrWhiteSpace(filePath))
        {
            if (_previewKindBadge is not null) _previewKindBadge.Text = "Idle";
            if (_previewEmptyText is not null)
            {
                _previewEmptyText.Text = "Select any file on the left to preview images, text, or Quick Look items.";
                _previewEmptyText.IsVisible = true;
            }

            return;
        }

        if (_previewKindBadge is not null) _previewKindBadge.Text = "Loading...";
        if (_previewEmptyText is not null)
        {
            _previewEmptyText.Text = "Loading preview...";
            _previewEmptyText.IsVisible = true;
        }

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
            result.Image?.Dispose();
            return;
        }

        switch (result.Kind)
        {
            case FilePreviewKind.Image:
            case FilePreviewKind.QuickLookThumbnail:
                _currentBitmap = result.Image;
                if (_previewKindBadge is not null) _previewKindBadge.Text = result.StatusNote;
                if (_previewImageControl is not null)
                {
                    _previewImageControl.Source = _currentBitmap;
                    _previewImageControl.IsVisible = true;
                }

                if (_previewEmptyText is not null) _previewEmptyText.IsVisible = false;
                break;

            case FilePreviewKind.Text:
                if (_previewKindBadge is not null) _previewKindBadge.Text = result.StatusNote;
                if (_previewTextBox is not null) _previewTextBox.Text = result.TextContent ?? string.Empty;
                if (_previewTextScroll is not null) _previewTextScroll.IsVisible = true;
                if (_previewEmptyText is not null) _previewEmptyText.IsVisible = false;
                break;

            default:
                if (_previewKindBadge is not null) _previewKindBadge.Text = "No OS preview";
                if (_previewEmptyText is not null)
                {
                    _previewEmptyText.Text = string.IsNullOrWhiteSpace(result.StatusNote)
                        ? "Preview unavailable for this file type. Click 'View File' to open it."
                        : result.StatusNote;
                    _previewEmptyText.IsVisible = true;
                }

                break;
        }
    }

    private void ClearPreviewBitmap()
    {
        if (_previewImageControl is not null)
        {
            _previewImageControl.Source = null;
        }

        _currentBitmap?.Dispose();
        _currentBitmap = null;
    }

    private void ClearPreviewVisuals(string message)
    {
        _previewCts?.Cancel();
        ClearPreviewBitmap();
        if (_previewImageControl is not null) _previewImageControl.IsVisible = false;
        if (_previewTextScroll is not null) _previewTextScroll.IsVisible = false;
        if (_previewKindBadge is not null) _previewKindBadge.Text = "Idle";
        if (_previewEmptyText is not null)
        {
            _previewEmptyText.Text = message;
            _previewEmptyText.IsVisible = true;
        }
    }
}
