// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Core.Mvp.Services;
using Core.UI.Adwaita;

namespace Core.UI.Notifications;

internal class NotificationHost : Grid
{
    private const int MaxToasts = 10;

    internal const double MaxToastWidth = 720;

    private static readonly TimeSpan MinimumTick = TimeSpan.FromMilliseconds(10);

    private readonly Border _banner;
    private readonly TextBlock _bannerGlyph;
    private readonly TextBlock _bannerText;
    private readonly Button _bannerClose;
    private readonly StackPanel _toasts;
    private readonly TimeProvider _timeProvider;
    private readonly List<Toast> _pending = [];
    private DispatcherTimer? _timer;
    private NotificationOptions _options = NotificationOptions.Default;
    private MessageSeverity _bannerSeverity = MessageSeverity.Information;

    public NotificationHost()
        : this(TimeProvider.System)
    {
    }

    internal NotificationHost(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
        RowDefinitions = new RowDefinitions("Auto,*");

        _bannerGlyph = new TextBlock
        {
            Width = 18,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ThemeBrushes.Resolve("ForegroundBrush"),
        };
        _bannerText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = ThemeBrushes.Resolve("ForegroundBrush") };
        _bannerClose = CreateDismissButton("Dismiss the message");
        _bannerClose.Margin = new Thickness(8, 0, 0, 0);
        _bannerClose.VerticalAlignment = VerticalAlignment.Center;
        _bannerClose.Click += (_, _) => DismissBanner();

        var bannerContent = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        bannerContent.Children.Add(_bannerGlyph);
        SetColumn(_bannerText, 1);
        bannerContent.Children.Add(_bannerText);
        SetColumn(_bannerClose, 2);
        bannerContent.Children.Add(_bannerClose);

        _banner = new Border
        {
            IsVisible = false,
            Padding = new Thickness(12, 6),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Background = ThemeBrushes.Resolve("SurfaceRaisedBrush"),
            BorderBrush = ThemeBrushes.Resolve("BorderBrush"),
            Child = bannerContent,
        };

        _toasts = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };

        SetRow(_banner, 0);
        SetRow(_toasts, 1);
        Children.Add(_banner);
        Children.Add(_toasts);

        ApplyOptions();
    }

    public TimeSpan ToastDuration
    {
        get => _options.ToastDuration;
        set => Options = _options with { ToastDuration = value };
    }

    public NotificationOptions Options
    {
        get => _options;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _options = value;
            ApplyOptions();
        }
    }

    public bool IsBannerOpen => _banner.IsVisible;

    internal StackPanel ToastStack => _toasts;

    internal Button BannerDismissButton => _bannerClose;

    public int ToastCount => _toasts.Children.Count;

    internal bool IsTimerArmed => _timer?.IsEnabled == true;

    internal TimeSpan? TimerInterval => _timer?.Interval;

    internal IReadOnlyList<Border> ToastViews => [.. _pending.Select(toast => toast.Control)];

    internal IReadOnlyList<Button> ToastDismissButtons => [.. _pending.Select(toast => toast.Dismiss)];

    internal IReadOnlyList<TextBlock> ToastTextViews => [.. _pending.Select(toast => toast.Text)];

    public void Show(string message, MessageSeverity severity)
    {
        ArgumentNullException.ThrowIfNull(message);

        var toast = CreateToast(message, severity, _timeProvider.GetUtcNow() + _options.ToastDuration);
        toast.Dismiss.IsVisible = _options.IsToastDismissible;
        toast.Dismiss.Click += (_, _) => DismissToast(toast);

        _toasts.Children.Add(toast.Control);
        _pending.Add(toast);

        while (_pending.Count > MaxToasts)
        {
            RemoveAt(0);
        }

        ArmTimer();
    }

    public void Banner(string message, MessageSeverity severity)
    {
        ArgumentNullException.ThrowIfNull(message);

        _bannerSeverity = severity;
        _bannerText.Text = message;
        _bannerGlyph.Text = Glyph(severity);
        _bannerGlyph.Foreground = Tone(severity);
        _bannerText.Foreground = Tone(severity);
        _banner.Background = Wash(severity);
        _banner.BorderBrush = Tone(severity);
        _bannerClose.IsVisible = _options.IsBannerDismissible;
        _banner.IsVisible = true;
    }

    public void DismissBanner()
    {
        _banner.IsVisible = false;
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        _timer?.Stop();
        _timer = null;
    }

    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        ArmTimer();
    }

    internal static IBrush Tone(MessageSeverity severity)
    {
        return ThemeBrushes.Resolve(severity switch
        {
            MessageSeverity.Success => "SuccessBrush",
            MessageSeverity.Warning => "WarningBrush",
            MessageSeverity.Error => "ErrorBrush",
            _ => "PrimaryBrush",
        });
    }

    internal static IBrush Wash(MessageSeverity severity)
    {
        return ThemeBrushes.Resolve(severity switch
        {
            MessageSeverity.Success => "SuccessWashBrush",
            MessageSeverity.Warning => "WarnWashBrush",
            MessageSeverity.Error => "DangerWashBrush",
            _ => "AccentWashBrush",
        });
    }

    internal static string Glyph(MessageSeverity severity) => severity switch
    {
        MessageSeverity.Success => "\u2713",
        MessageSeverity.Warning => "!",
        MessageSeverity.Error => "\u2715",
        _ => "i",
    };

    internal void ApplyTheme()
    {
        _bannerGlyph.Foreground = Tone(_bannerSeverity);
        _bannerText.Foreground = Tone(_bannerSeverity);
        _bannerClose.Foreground = ThemeBrushes.Resolve("ForegroundBrush");
        _banner.Background = Wash(_bannerSeverity);
        _banner.BorderBrush = Tone(_bannerSeverity);

        foreach (var toast in _pending)
        {
            toast.Control.Background = Wash(toast.Severity);
            toast.Control.BorderBrush = Tone(toast.Severity);
            toast.Glyph.Foreground = Tone(toast.Severity);
            toast.Text.Foreground = Tone(toast.Severity);
            toast.Dismiss.Foreground = ThemeBrushes.Resolve("ForegroundBrush");
        }
    }

    internal Border BannerView => _banner;

    internal TextBlock BannerTextView => _bannerText;

    private void ApplyOptions()
    {
        var stretched = _options.IsToastStretched;

        _toasts.MaxWidth = stretched ? MaxToastWidth : double.PositiveInfinity;
        _toasts.HorizontalAlignment = stretched || _options.ToastPlacement == NotificationPlacement.TopCenter
            ? HorizontalAlignment.Center
            : HorizontalAlignment.Right;
        _toasts.VerticalAlignment = _options.ToastPlacement == NotificationPlacement.TopCenter
            ? VerticalAlignment.Top
            : VerticalAlignment.Bottom;

        _bannerClose.IsVisible = _options.IsBannerDismissible;

        foreach (var toast in _pending)
        {
            toast.Dismiss.IsVisible = _options.IsToastDismissible;
        }
    }

    internal void Expire()
    {
        _timer?.Stop();
        _toasts.Children.Clear();
        _pending.Clear();
    }

    internal void ExpireDue()
    {
        var now = _timeProvider.GetUtcNow();

        for (var index = _pending.Count - 1; index >= 0; index--)
        {
            if (_pending[index].ExpiresAt <= now)
            {
                RemoveAt(index);
            }
        }

        ArmTimer();
    }

    private void ArmTimer()
    {
        if (_pending.Count == 0)
        {
            _timer?.Stop();
            return;
        }

        var delay = _pending.Min(toast => toast.ExpiresAt) - _timeProvider.GetUtcNow();

        if (delay < MinimumTick)
        {
            delay = MinimumTick;
        }

        _timer ??= CreateTimer();
        _timer.Stop();
        _timer.Interval = delay;
        _timer.Start();
    }

    private void DismissToast(Toast toast)
    {
        var index = _pending.IndexOf(toast);
        if (index >= 0)
        {
            RemoveAt(index);
        }

        ArmTimer();
    }

    private void RemoveAt(int index)
    {
        var toast = _pending[index];
        _pending.RemoveAt(index);
        _toasts.Children.Remove(toast.Control);
    }

    private DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer();
        timer.Tick += (_, _) => ExpireDue();
        return timer;
    }

    private static Button CreateDismissButton(string accessibleName)
    {
        var button = new Button
        {
            Content = new Avalonia.Controls.Shapes.Path { Data = ThemeIcons.Resolve("IconClose"), Classes = { "icon" } },
            Width = 24,
            Height = 24,
            MinWidth = 24,
            MinHeight = 24,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        button.Classes.Add("flat");
        AutomationProperties.SetName(button, accessibleName);
        return button;
    }

    private static Toast CreateToast(string message, MessageSeverity severity, DateTimeOffset expiresAt)
    {
        var glyph = new TextBlock
        {
            Text = Glyph(severity),
            Width = 18,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Tone(severity),
        };
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Tone(severity),
        };
        var dismiss = CreateDismissButton("Dismiss the notification");
        dismiss.Margin = new Thickness(8, 0, 0, 0);
        dismiss.VerticalAlignment = VerticalAlignment.Center;

        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        content.Children.Add(glyph);
        SetColumn(text, 1);
        content.Children.Add(text);
        SetColumn(dismiss, 2);
        content.Children.Add(dismiss);

        var control = new Border
        {
            Padding = new Thickness(12, 8),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Wash(severity),
            BorderThickness = new Thickness(1),
            BorderBrush = Tone(severity),
            Child = content,
        };

        return new Toast(control, glyph, text, dismiss, severity, expiresAt);
    }

    private sealed record Toast(Border Control, TextBlock Glyph, TextBlock Text, Button Dismiss, MessageSeverity Severity, DateTimeOffset ExpiresAt);
}
