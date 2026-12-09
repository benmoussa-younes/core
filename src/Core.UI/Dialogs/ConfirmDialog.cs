// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Core.Mvp.Services;
using Core.UI.Adwaita;

namespace Core.UI.Dialogs;

internal class ConfirmDialog : Grid
{
    private readonly TextBlock _title;
    private readonly TextBlock _body;
    private readonly Button _confirm;
    private readonly Button _alternative;
    private readonly Button _cancel;
    private readonly Border _card;
    private readonly Action<Control>? _beginModal;
    private readonly Action? _endModal;
    private TaskCompletionSource<ConfirmResult>? _completion;

    public ConfirmDialog()
        : this(null, null)
    {
    }

    internal ConfirmDialog(Action<Control>? beginModal, Action? endModal)
    {
        _beginModal = beginModal;
        _endModal = endModal;
        IsVisible = false;
        Background = ThemeBrushes.Resolve("ScrimBrush");

        _title = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = ThemeBrushes.Resolve("ForegroundBrush") };
        _body = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = ThemeBrushes.Resolve("MutedForegroundBrush") };

        _cancel = new Button();
        _cancel.Classes.Add("flat");
        _cancel.Click += (_, _) => Complete(ConfirmResult.Cancel);

        _alternative = new Button { IsVisible = false };
        _alternative.Classes.Add("flat");
        _alternative.Click += (_, _) => Complete(ConfirmResult.Alternative);

        _confirm = new Button();
        _confirm.Classes.Add("primary");
        _confirm.Click += (_, _) => Complete(ConfirmResult.Accept);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
        };
        buttons.Children.Add(_alternative);
        buttons.Children.Add(_cancel);
        buttons.Children.Add(_confirm);

        var content = new StackPanel();
        content.Children.Add(_title);
        content.Children.Add(_body);
        content.Children.Add(buttons);

        _card = new Border
        {
            Background = ThemeBrushes.Resolve("BackgroundBrush"),
            BorderBrush = ThemeBrushes.Resolve("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(20),
            MinWidth = 320,
            MaxWidth = 480,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            Child = content,
        };

        Children.Add(_card);

        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
            {
                Complete(ConfirmResult.Cancel);
                args.Handled = true;
            }
        };
    }

    public bool IsOpen => IsVisible;

    internal Button ConfirmButton => _confirm;

    internal Button AlternativeButton => _alternative;

    internal Button CancelButton => _cancel;

    internal TextBlock BodyBlock => _body;

    public Task<ConfirmResult> ShowAsync(ConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_completion is not null)
        {
            throw new InvalidOperationException("A confirmation is already showing; answer or dismiss it first.");
        }

        _title.Text = request.Title;
        _body.Text = request.Body;
        _body.IsVisible = request.Body.Length > 0;
        _confirm.Content = request.ConfirmLabel;
        _alternative.Content = request.AlternativeLabel;
        _alternative.IsVisible = request.AlternativeLabel.Length > 0;
        _cancel.Content = request.CancelLabel;

        _confirm.Classes.Set("destructive", request.Destructive);

        var completion = new TaskCompletionSource<ConfirmResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _completion = completion;
        IsVisible = true;

        _beginModal?.Invoke(this);
        _cancel.Focus();

        return completion.Task;
    }

    internal void ApplyTheme()
    {
        Background = ThemeBrushes.Resolve("ScrimBrush");
        _card.Background = ThemeBrushes.Resolve("BackgroundBrush");
        _card.BorderBrush = ThemeBrushes.Resolve("BorderBrush");
        _title.Foreground = ThemeBrushes.Resolve("ForegroundBrush");
        _body.Foreground = ThemeBrushes.Resolve("MutedForegroundBrush");
    }

    private void Complete(ConfirmResult result)
    {
        var completion = _completion;
        _completion = null;

        if (completion is null)
        {
            return;
        }

        IsVisible = false;
        _endModal?.Invoke();
        completion.TrySetResult(result);
    }

    internal void Dismiss() => Complete(ConfirmResult.Cancel);

    internal void Dismiss(Task<ConfirmResult> task)
    {
        if (ReferenceEquals(_completion?.Task, task))
        {
            Complete(ConfirmResult.Cancel);
        }
    }
}
