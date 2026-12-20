using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using Screeny.Features;
using Screeny.Hotkeys;
using Screeny.Overlay;
using Screeny.Localization;
using Screeny.Logging;
using Screeny.Ocr;
using Screeny.Ocr.Tesseract;
using Screeny.Themes;

namespace Screeny.Settings;

/// <summary>
/// Settings window. Saving delegated to App: hotkey re-registration may fail (busy) —
/// then show error under entry and keep window open. Validation errors red under own field.
/// </summary>
public partial class SettingsWindow : ChromeWindow
{
    public const int MinLimit = 1, MaxLimit = 500;

    private readonly Func<AppSettings, SettingsApplyError?> _apply;
    private readonly List<ComboBox> _letters = new();
    private bool _swapping;

    private void FillFonts(string current)
    {
        var system = new ComboBoxItem();
        Loc.Bind(system, ContentControl.ContentProperty, "Settings.DefaultFont");
        FontInput.Items.Add(system);
        if (current.Length > 0) FontInput.Items.Add(current);
        FontInput.SelectedIndex = current.Length > 0 ? 1 : 0;
        FontInput.DropDownOpened += LoadInstalledFonts;
    }

    private void LoadInstalledFonts(object? sender, EventArgs e)
    {
        FontInput.DropDownOpened -= LoadInstalledFonts;
        foreach (var name in System.Windows.Media.Fonts.SystemFontFamilies.Select(f => f.Source).Distinct().Order())
            if (!name.StartsWith('@') && name.IndexOfAny(['#', '/', '\\', ':', ',']) < 0 && !FontInput.Items.Contains(name))
                FontInput.Items.Add(name);
    }

    private void OnLettersChanged(object sender, RoutedEventArgs e) =>
        LetterPanel.Visibility = LettersInput.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void FillLetters(string current)
    {
        foreach (var tool in ToolbarControl.Tools)
        {
            var row = new DockPanel { Width = 212, Margin = new Thickness(0, 4, 12, 0) };
            var box = new ComboBox { Width = 70, ItemsSource = AppSettings.AvailableLetters.ToCharArray(), SelectedItem = current[_letters.Count] };
            Loc.Bind(box, AutomationProperties.NameProperty, tool.NameKey);
            box.SelectionChanged += SwapLetters;
            _letters.Add(box);
            DockPanel.SetDock(box, Dock.Right);
            row.Children.Add(box);
            var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Loc.Bind(label, TextBlock.TextProperty, tool.NameKey);
            row.Children.Add(label);
            LetterPanel.Children.Add(row);
        }
    }

    private void SwapLetters(object sender, SelectionChangedEventArgs e)
    {
        if (_swapping || e.RemovedItems.Count == 0 || e.AddedItems.Count == 0) return;
        var other = _letters.FirstOrDefault(box => box != sender && Equals(box.SelectedItem, e.AddedItems[0]));
        if (other == null) return;
        _swapping = true;
        try { other.SelectedItem = e.RemovedItems[0]; }
        finally { _swapping = false; }
    }

    private readonly List<CustomRow> _customRows = new();

    /// <summary>Custom combo row: field, X and error under field. Enabled saved as in settings.</summary>
    private sealed record CustomRow(FrameworkElement Root, HotkeyBox Box, TextBlock Error, bool Enabled);

    /// <param name="current">Current settings (not modified by window).</param>
    /// <param name="hotkeys">What actually works now: busy entries and fallback hotkey shown as tooltips.</param>
    /// <param name="printScreenReserved">PrintScreen taken by Windows system screen capture.</param>
    /// <param name="apply">Apply and save; returns error or null.</param>
    internal SettingsWindow(AppSettings current, HotkeyReport hotkeys, bool printScreenReserved, bool startupEnabled,
        Func<AppSettings, SettingsApplyError?> apply, Modules.IPreciseOcrHost? preciseOcr, TesseractModels models)
    {
        InitializeComponent();
        _apply = apply;

        LanguagePicker.Fill(LanguageInput, current.Language);
        ShowHotkeys(current, hotkeys);
        PrintScreenWarning.Visibility = printScreenReserved ? Visibility.Visible : Visibility.Collapsed;

        FolderInput.Text = current.HistoryFolder;
        LimitInput.Text = current.HistoryLimit.ToString();
        CopyInput.IsChecked = current.CopyOnCapture;
        FillQuickCopy(current.QuickCopyButton);
        CompactInput.IsChecked = current.CompactToolbar;
        BlurInput.IsChecked = current.CompactBlur;
        SolidInput.IsChecked = current.SolidOutline;
        FillFonts(current.InterfaceFont);
        FillLetters(current.ToolLetters);
        LettersInput.IsChecked = current.LetterShortcuts;
        AccentInput.IsChecked = current.WindowsAccent;
        StartupInput.IsChecked = startupEnabled;
        ExcludePinsInput.IsChecked = current.ExcludePinsFromCapture;
        KeepOriginalsInput.IsChecked = current.KeepOriginals;
        SnapInput.IsChecked = current.SnapEnabled;
        UpdatesInput.IsChecked = current.CheckForUpdates;

        _current = current;
        _features = new FeatureCheckList(FeaturesPanel, current.DisabledFeatures);
        var paddle = preciseOcr is null ? null : new PreciseOcrPanel(preciseOcr);
        _initialEngine = current.SelectedOcrEngine();
        _ocrEngine = new OcrEnginePanel(_initialEngine, models, paddle);
        _features.AddBelow(FeatureCatalog.Ocr, _ocrEngine.Root);
        _features.Changed += ShowFeatureFields;
        ShowFeatureFields();
        // Content scrolls, bottom buttons always visible: window not taller than 780 DIP and work area of its monitor
        // (ChromeWindow fits it on open and monitor change).
        NaturalMaxHeight = 780;
        // Update client App creates after windows from startup keys (--settings): version and state after window load.
        Loaded += (_, _) => InitAbout();
        Loc.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            Loc.Changed -= OnLanguageChanged;
            _prepareTesseract?.Cancel();
        };
    }

    /// <summary>
    /// Language changed while window open (wizard opened from here): XAML labels updated, here — code-built.
    /// Already shown errors stay in old language until next validation.
    /// </summary>
    private void OnLanguageChanged()
    {
        LanguagePicker.Relabel(LanguageInput);
        FillQuickCopy(SelectedQuickCopy);
        ShowCurrentProblems(_report); // hotkey problem texts rebuilt in new language
        _ocrEngine.RefreshLanguage();
        ShowAboutStatus();
    }

    private void FillQuickCopy(QuickCopyButton selected)
    {
        QuickCopyInput.Items.Clear();
        foreach (var button in Enum.GetValues<QuickCopyButton>())
            QuickCopyInput.Items.Add(new ComboBoxItem { Tag = button, Content = Loc.T($"QuickCopy.{button}"), IsSelected = button == selected });
    }

    private QuickCopyButton SelectedQuickCopy => QuickCopyInput.SelectedItem is ComboBoxItem { Tag: QuickCopyButton button } ? button : _current.QuickCopyButton;

    private HotkeySpec? _fallback;
    private HotkeyReport _report = HotkeyReport.Empty;

    private void ShowFallbackHint()
    {
        HotkeyHint.Visibility = _fallback is null ? Visibility.Collapsed : Visibility.Visible;
        if (_fallback is { } fb) HotkeyHint.Text = Loc.F("Settings.FallbackActive", fb);
    }

    private readonly AppSettings _current;
    private readonly FeatureCheckList _features;
    private readonly OcrEnginePanel _ocrEngine;
    private OcrEngineChoice _initialEngine;
    private CancellationTokenSource? _prepareTesseract;

    internal void RefreshOcrEngine()
    {
        var live = _current.SelectedOcrEngine();
        if (_ocrEngine.Selected == _initialEngine) _ocrEngine.Select(live);
        _initialEngine = live;
        _ocrEngine.Refresh();
    }

    /// <summary>
    /// Wizard opened from here (“Check conflicts…”) applied its choice: hotkeys and “Check for updates” — from
    /// current settings again, features — only untouched here (<see cref="FeatureCheckList.Sync"/>). Else “Save” would return
    /// what was at window open.
    /// </summary>
    public void RefreshFromLiveSettings(HotkeyReport hotkeys)
    {
        ShowHotkeys(_current, hotkeys);
        LanguagePicker.Select(LanguageInput, _current.Language);
        UpdatesInput.IsChecked = _current.CheckForUpdates;
        _features.Sync(_current.DisabledFeatures);
        ShowFeatureFields();
    }

    private void ShowHotkeys(AppSettings current, HotkeyReport hotkeys)
    {
        foreach (var block in new[] { PrintScreenError, WinShiftSError, HotkeysError }) block.Visibility = Visibility.Collapsed;
        _fallback = null;
        HotkeyHint.Visibility = Visibility.Collapsed;
        _customRows.Clear();
        CustomRows.Children.Clear();
        PrintScreenInput.IsChecked = current.IsHotkeyEnabled(HotkeyKind.PrintScreen);
        WinShiftSInput.IsChecked = current.IsHotkeyEnabled(HotkeyKind.WinShiftS);
        foreach (var b in current.Hotkeys.Where(b => b.Kind == HotkeyKind.Custom))
            AddCustomRow(HotkeyParser.TryParse(b.Spec ?? "", out var spec) ? spec : null, b.Enabled);
        ShowCurrentProblems(hotkeys);
    }

    /// <summary>Disabled feature fields disappear immediately (history — section, “Enter copies”; pin — its checkbox).</summary>
    private void ShowFeatureFields()
    {
        bool history = _features.IsOn(FeatureCatalog.History);
        HistorySection.Visibility = CopyInput.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        StartupInput.Margin = new Thickness(0, history ? 12 : 0, 0, 0); // first checkbox of section — no top margin
        ExcludePinsInput.Visibility = _features.IsOn(FeatureCatalog.Pins) ? Visibility.Visible : Visibility.Collapsed;
        _ocrEngine.Root.Visibility = _features.IsOn(FeatureCatalog.Ocr) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Entries not working now (busy, hook failed) and fallback hotkey — tooltips.</summary>
    private void ShowCurrentProblems(HotkeyReport report)
    {
        _report = report;
        foreach (var state in report.Entries)
        {
            if (state.Status is not (HotkeyStatus.Busy or HotkeyStatus.Failed) || state.Message is null) continue;
            if (ErrorTargetFor(state.Binding) is { } target) ShowError(target, state.Message);
        }
        _fallback = report.Fallback;
        ShowFallbackHint();
    }

    private CustomRow AddCustomRow(HotkeySpec? spec, bool enabled = true)
    {
        var box = new HotkeyBox { Spec = spec };
        var remove = new Button { Content = "\uE711", Style = (Style)FindResource("IconButton"), Margin = new Thickness(4, 0, 0, 0) };
        Loc.Bind(box, ToolTipProperty, "Hotkeys.BoxTip");
        Loc.Bind(remove, ToolTipProperty, "Settings.RemoveShortcut");
        var error = new TextBlock { Style = (Style)FindResource("ErrorText") };
        var line = new DockPanel();
        DockPanel.SetDock(remove, Dock.Right);
        line.Children.Add(remove);
        line.Children.Add(box);
        var root = new StackPanel { Margin = new Thickness(0, _customRows.Count == 0 ? 0 : 8, 0, 0) };
        root.Children.Add(line);
        root.Children.Add(error);
        var row = new CustomRow(root, box, error, enabled);
        remove.Click += (_, _) => RemoveCustomRow(row);
        Loc.Bind(remove, AutomationProperties.NameProperty, "Settings.RemoveShortcut");
        Loc.Bind(box, AutomationProperties.NameProperty, "Hotkeys.CustomName");
        _customRows.Add(row);
        CustomRows.Children.Add(root);
        return row;
    }

    private void RemoveCustomRow(CustomRow row)
    {
        _customRows.Remove(row);
        CustomRows.Children.Remove(row.Root);
        if (_customRows.Count > 0) _customRows[0].Root.Margin = new Thickness(0);
        AddCustomButton.Focus();
    }

    private void OnAddCustom(object sender, RoutedEventArgs e)
    {
        var row = AddCustomRow(null);
        row.Box.Focus();
    }

    /// <summary>“How to disable”: Windows page with “Use Print Screen key to open screen capture” setting.</summary>
    private void OnOpenKeyboardSettings(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:easeofaccess-keyboard") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Error("Open keyboard settings failed", ex);
            ShowError(PrintScreenError, Loc.T("Settings.OpenSettingsFailed"));
        }
    }

    /// <summary>Conflict wizard with other screenshot programs (same as first run).</summary>
    private void OnCheckConflicts(object sender, RoutedEventArgs e) => (Application.Current as App)?.ShowSetupWizard();

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.T("Settings.HistoryFolderDialog") };
        if (Directory.Exists(FolderInput.Text)) dialog.InitialDirectory = FolderInput.Text;
        if (dialog.ShowDialog(this) == true) FolderInput.Text = dialog.FolderName;
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        if (_prepareTesseract is not null) return;
        ClearErrors();
        if (CollectHotkeys() is not { } hotkeys) return;
        // Hidden history fields not validated (error under them invisible) and saved as were — KeepHiddenSettings.
        bool history = _features.IsOn(FeatureCatalog.History);
        var folder = FolderInput.Text.Trim();
        int limit = _current.HistoryLimit;
        if (history && (folder.Length == 0 || !Path.IsPathFullyQualified(folder))) { ShowError(FolderError, Loc.T("Settings.FolderRequired")); return; }
        if (history && (!int.TryParse(LimitInput.Text.Trim(), out limit) || limit < MinLimit || limit > MaxLimit))
        { ShowError(LimitError, Loc.F("Settings.LimitInvalid", MinLimit, MaxLimit)); return; }

        // Only fields window edits: App transfers to current settings object,
        // others (LastColor, LastThickness) stay.
        var updated = new AppSettings
        {
            Hotkeys = hotkeys,
            HistoryFolder = folder,
            HistoryLimit = limit,
            CopyOnCapture = CopyInput.IsChecked == true,
            QuickCopyButton = SelectedQuickCopy,
            CompactToolbar = CompactInput.IsChecked == true,
            CompactBlur = BlurInput.IsChecked == true,
            SolidOutline = SolidInput.IsChecked == true,
            InterfaceFont = FontInput.SelectedItem as string ?? "",
            LetterShortcuts = LettersInput.IsChecked == true,
            ToolLetters = new string(_letters.Select(box => (char)box.SelectedItem).ToArray()),
            WindowsAccent = AccentInput.IsChecked == true,
            StartWithWindows = StartupInput.IsChecked == true,
            ExcludePinsFromCapture = ExcludePinsInput.IsChecked == true,
            KeepOriginals = KeepOriginalsInput.IsChecked == true,
            SnapEnabled = SnapInput.IsChecked == true,
            CheckForUpdates = UpdatesInput.IsChecked == true,
            Language = LanguagePicker.Selected(LanguageInput),
            DisabledFeatures = FeatureGate.MergeDisabled(_current.DisabledFeatures, _features.Changes), // _current — live settings
        };
        updated.SelectOcrEngine(_ocrEngine.Selected);
        FeatureGate.KeepHiddenSettings(updated, _current);
        if (updated.IsFeatureOn(FeatureCatalog.Ocr) && updated.TesseractOcr && !await PrepareTesseractAsync()) return;
        if (_apply(updated) is { } error)
        {
            ShowError(error.Hotkey is { } b ? ErrorTargetFor(b) ?? GeneralError : GeneralError, error.Message);
            return;
        }
        Close();
    }

    private async Task<bool> PrepareTesseractAsync()
    {
        using var pending = new CancellationTokenSource();
        _prepareTesseract = pending;
        SaveButton.IsEnabled = SettingsForm.IsEnabled = false;
        try { return await _ocrEngine.PrepareAsync(pending.Token) && !pending.IsCancellationRequested; }
        finally
        {
            _prepareTesseract = null;
            SaveButton.IsEnabled = SettingsForm.IsEnabled = true;
        }
    }

    /// <summary>
    /// Hotkey list from window or null on error (shown under field). Empty custom strings skipped; invalid (<see cref="HotkeyRules"/>), duplicates and PrintScreen rejected; at least one hotkey must be enabled.
    ///
    ///
    /// </summary>
    private List<HotkeyBinding>? CollectHotkeys()
    {
        var list = new List<HotkeyBinding>
        {
            HotkeyBinding.PrintScreen(PrintScreenInput.IsChecked == true),
            HotkeyBinding.WinShiftS(WinShiftSInput.IsChecked == true),
        };
        var seen = new HashSet<HotkeySpec>();
        bool ok = true;
        foreach (var row in _customRows)
        {
            if (row.Box.Spec is not { } spec) continue;
            string? error = spec == HotkeySpec.PrintScreen ? Loc.T("Hotkeys.PrintScreenUseBox")
                : HotkeyRules.Validate(spec) ?? (seen.Add(spec) ? null : Loc.T("Settings.DuplicateShortcut"));
            if (error is not null) { ShowError(row.Error, error); ok = false; continue; }
            list.Add(HotkeyBinding.Custom(spec.ToString(), row.Enabled));
        }
        if (!ok) return null;
        if (!list.Any(b => b.Enabled))
        {
            ShowError(HotkeysError, Loc.T("Hotkeys.NeedOne"));
            return null;
        }
        return list;
    }

    /// <summary>Where to show entry error: under checkbox or under custom combo row.</summary>
    private TextBlock? ErrorTargetFor(HotkeyBinding binding) => binding.Kind switch
    {
        HotkeyKind.PrintScreen => PrintScreenError,
        HotkeyKind.WinShiftS => WinShiftSError,
        _ => _customRows.FirstOrDefault(r => r.Box.Spec is { } s && s == binding.ToRegisterSpec())?.Error,
    };

    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void ShowError(TextBlock target, string message)
    {
        target.Text = message;
        target.Visibility = Visibility.Visible;
    }

    private void ClearErrors()
    {
        foreach (var block in new[] { PrintScreenError, WinShiftSError, HotkeysError, FolderError, LimitError, GeneralError })
            block.Visibility = Visibility.Collapsed;
        foreach (var row in _customRows) row.Error.Visibility = Visibility.Collapsed;
    }
}
