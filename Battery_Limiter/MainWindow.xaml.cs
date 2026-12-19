using Battery_Limiter.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Battery_Limiter;

public sealed partial class MainWindow : Window
{
    private const int WindowWidth = 540;
    private const int WindowHeight = 420;
    private const int DefaultUpperLimit = 80;
    private const int DefaultLowerLimit = 20;

    private readonly BatteryMonitorService _monitorService;
    private bool _isSyncingSliders;

    public MainWindow(BatteryMonitorService monitorService)
    {
        InitializeComponent();

        _monitorService = monitorService;

        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        SetWindowIcon();

        LoadLimits();
        AutostartCheckBox.IsChecked = AutostartService.IsEnabled();
    }

    private void SetWindowIcon()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "BatteryLimiter.ico");
        if (!File.Exists(iconPath))
        {
            return;
        }

        try
        {
            AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // Keep the default window icon if the custom icon cannot be loaded.
        }
    }

    private void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        double scale = RootGrid.XamlRoot.RasterizationScale;
        int width = (int)Math.Round(WindowWidth * scale);
        int height = (int)Math.Round(WindowHeight * scale);

        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        if (displayArea is null)
        {
            AppWindow.Resize(new SizeInt32(width, height));
            return;
        }

        var workArea = displayArea.WorkArea;
        int x = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
        int y = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);

        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    private void LoadLimits()
    {
        int upper = DefaultUpperLimit;
        int lower = DefaultLowerLimit;

        try
        {
            ConfigurationService.init();

            int configuredUpper = ConfigurationService.fetchLimit('u');
            int configuredLower = ConfigurationService.fetchLimit('l');

            if (IsValidUpperLimit(configuredUpper) &&
                IsValidLowerLimit(configuredLower) &&
                configuredUpper > configuredLower)
            {
                upper = configuredUpper;
                lower = configuredLower;
            }
        }
        catch
        {
            // Fall back to the defaults if the configuration cannot be read.
        }

        UpperLimitSlider.Value = upper;
        LowerLimitSlider.Value = lower;
        UpdateLimitLabels();

        UpperLimitSlider.ValueChanged += UpperLimitSlider_ValueChanged;
        LowerLimitSlider.ValueChanged += LowerLimitSlider_ValueChanged;
    }

    private void UpperLimitSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_isSyncingSliders)
        {
            return;
        }

        int upper = (int)Math.Round(e.NewValue);

        if (upper <= LowerLimitSlider.Value)
        {
            _isSyncingSliders = true;
            LowerLimitSlider.Value = Math.Max(LowerLimitSlider.Minimum, upper - 1);
            _isSyncingSliders = false;
        }

        UpdateLimitLabels();
        SaveStatusText.Text = string.Empty;
    }

    private void LowerLimitSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_isSyncingSliders)
        {
            return;
        }

        int lower = (int)Math.Round(e.NewValue);

        if (lower >= UpperLimitSlider.Value)
        {
            _isSyncingSliders = true;
            UpperLimitSlider.Value = Math.Min(UpperLimitSlider.Maximum, lower + 1);
            _isSyncingSliders = false;
        }

        UpdateLimitLabels();
        SaveStatusText.Text = string.Empty;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        int upper = (int)Math.Round(UpperLimitSlider.Value);
        int lower = (int)Math.Round(LowerLimitSlider.Value);

        try
        {
            ConfigurationService.init();

            bool upperSaved = ConfigurationService.setLimit('u', upper) == 0;
            bool lowerSaved = ConfigurationService.setLimit('l', lower) == 0;

            if (upperSaved && lowerSaved)
            {
                SaveStatusText.Text = "Saved";
                _monitorService.RequestReload();
            }
            else
            {
                SaveStatusText.Text = "Couldn't save changes.";
            }
        }
        catch
        {
            SaveStatusText.Text = "Couldn't save changes.";
        }
    }

    private void AutostartCheckBox_Click(object sender, RoutedEventArgs e)
    {
        bool enable = AutostartCheckBox.IsChecked == true;

        if (!AutostartService.SetEnabled(enable))
        {
            AutostartCheckBox.IsChecked = !enable;
            SaveStatusText.Text = "Couldn't update startup setting.";
            return;
        }

        SaveStatusText.Text = enable ? "Startup enabled" : "Startup disabled";
    }

    private void UpdateLimitLabels()
    {
        UpperLimitValueText.Text = $"{(int)Math.Round(UpperLimitSlider.Value)}%";
        LowerLimitValueText.Text = $"{(int)Math.Round(LowerLimitSlider.Value)}%";
    }

    private static bool IsValidUpperLimit(int value) => value is >= 1 and <= 100;

    private static bool IsValidLowerLimit(int value) => value is >= 0 and <= 99;
}
