using Avalonia.Controls.Notifications;
using v2rayN.Desktop.Base;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class RocketMainWindow : WindowBase<RocketMainViewModel>
{
    private readonly WindowNotificationManager? _notifier;

    public RocketMainWindow()
    {
        InitializeComponent();

        _notifier = new WindowNotificationManager(TopLevel.GetTopLevel(this))
        {
            MaxItems = 2,
            Position = NotificationPosition.TopCenter
        };

        this.WhenActivated(disposables =>
        {
            if (ViewModel == null) return;

            ViewModel.ReadClipboardInteraction.RegisterHandler(async interaction =>
            {
                var clip = await AvaUtils.GetClipboardData(this);
                interaction.SetOutput(clip);
            }).DisposeWith(disposables);

            ViewModel.ShowToastInteraction.RegisterHandler(interaction =>
            {
                if (!string.IsNullOrWhiteSpace(interaction.Input))
                {
                    _notifier?.Show(new Avalonia.Controls.Notifications.Notification(
                        null,
                        interaction.Input,
                        NotificationType.Information,
                        TimeSpan.FromSeconds(2.5)));
                }
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.OpenRoutingSettingInteraction.RegisterHandler(async interaction =>
            {
                var vm = new RoutingSettingViewModel();
                await AppManager.Instance.WindowDialog.ShowDialogAsync(vm);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.OpenDnsSettingInteraction.RegisterHandler(async interaction =>
            {
                var vm = new DNSSettingViewModel();
                await AppManager.Instance.WindowDialog.ShowDialogAsync(vm);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.OpenOptionSettingInteraction.RegisterHandler(async interaction =>
            {
                var vm = new OptionSettingViewModel();
                await AppManager.Instance.WindowDialog.ShowDialogAsync(vm);
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.OpenSubSettingInteraction.RegisterHandler(async interaction =>
            {
                var vm = new SubSettingViewModel();
                await AppManager.Instance.WindowDialog.ShowDialogAsync(vm);
                await ViewModel.RefreshNodesAsync();
                interaction.SetOutput(RxVoid.Default);
            }).DisposeWith(disposables);

            ViewModel.WhenAnyValue(vm => vm.IsDarkTheme)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(isDark =>
                {
                    if (Application.Current != null)
                    {
                        Application.Current.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
                    }
                    ConfigTextHandler.Config.UiItem.CurrentTheme = isDark ? nameof(ETheme.Dark) : nameof(ETheme.Light);
                })
                .DisposeWith(disposables);
        });

        Closing += async (_, _) =>
        {
            if (ViewModel != null)
            {
                await ViewModel.ShutdownCleanlyAsync();
            }
        };
    }

    public void ShowHideWindow(bool? blShow)
    {
        var show = blShow ?? !IsVisible;
        if (show)
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }
        else
        {
            Hide();
        }
    }
}
