using PatchPal.App.ViewModels;
using Wpf.Ui.Controls;
using Wpf.Ui.Extensions;

namespace PatchPal.App.Views.Pages;

public partial class UpdatesPage
{
    private readonly UpdatesViewModel _viewModel = new();
    private static bool _hasScannedOnLaunch;

    public UpdatesPage()
    {
        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.ConfirmInteraction = prompt => ConfirmAsync(prompt, "Update");
        _viewModel.ConfirmCloseInteraction = prompt => ConfirmAsync(prompt, "Close and finish");
        _viewModel.ConfirmSelfUpdateInteraction = prompt => ConfirmAsync(prompt, "Update and restart");

        _viewModel.BatchCompleted += summary =>
        {
            var message = $"Succeeded: {summary.Succeeded}   Failed: {summary.Failed}";
            if (summary.Waiting > 0)
                message += $"   Waiting for the app to close: {summary.Waiting}";
            if (summary.HistoryError is not null)
                message += $"\nCouldn't save to History: {summary.HistoryError}";
            var appearance = summary.Failed == 0 && summary.Waiting == 0 && summary.HistoryError is null
                ? ControlAppearance.Success
                : ControlAppearance.Caution;
            AppServices.SnackbarService.Show(
                "Upgrade finished", message, appearance,
                TimeSpan.FromSeconds(summary.HistoryError is null ? 5 : 10));
            _ = _viewModel.ScanAsync();                          // rescan after a batch
        };

        Loaded += async (_, _) =>
        {
            if (!_hasScannedOnLaunch && AppServices.Settings.ScanOnLaunch)
            {
                _hasScannedOnLaunch = true;
                await _viewModel.ScanAsync();
            }
        };

        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_viewModel.Rows);
        view.Filter = o => _viewModel.MatchesFilter((UpdateRowViewModel)o, _viewModel.FilterText);
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(UpdatesViewModel.FilterText)) view.Refresh();
        };
    }

    private static async Task<bool> ConfirmAsync(string prompt, string action)
    {
        var box = new Wpf.Ui.Controls.MessageBox
        {
            Title = "Confirm",
            Content = prompt,
            PrimaryButtonText = action,
            CloseButtonText = "Cancel",
        };
        return await box.ShowDialogAsync() == Wpf.Ui.Controls.MessageBoxResult.Primary;
    }
}
