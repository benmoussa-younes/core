// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Core.UI.Chrome;

internal class TabStrip : StackPanel
{
    private readonly Dictionary<string, TabEntry> _tabs = new(StringComparer.Ordinal);
    private readonly List<string> _order = [];
    private string? _selectedId;

    public TabStrip()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 2;
        IsVisible = false;
    }

    public event Action<string>? TabSelected;

    public event Action<string>? TabCloseRequested;

    public string? SelectedId => _selectedId;

    public int TabCount => _order.Count;

    public IReadOnlyList<string> TabIds => _order;

    internal bool IsDirty(string id) =>
        _tabs.TryGetValue(id, out var tab) && tab.Dirty.IsVisible;

    internal IReadOnlyList<Button> SelectButtons =>
        [.. _order.Select(id => _tabs[id].Select)];

    internal IReadOnlyList<Button> CloseButtons =>
        [.. _order.Select(id => _tabs[id].Close)];

    public void Open(string id, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(title);

        if (_tabs.TryGetValue(id, out var existing))
        {
            existing.Title.Text = title;
            AutomationProperties.SetName(existing.Select, title);
            AutomationProperties.SetName(existing.Close, $"Close {title}");
            SetSelected(id, raise: true);
            return;
        }

        var titleBlock = new TextBlock { Text = title, VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center };
        var dirty = new TextBlock
        {
            Text = "\u25CF",
            IsVisible = false,
            Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
        };

        var titleContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        titleContent.Children.Add(dirty);
        titleContent.Children.Add(titleBlock);

        var select = new Button { Content = titleContent };
        select.Classes.Add("tab");
        AutomationProperties.SetName(select, title);
        select.Click += (_, _) => SetSelected(id, raise: true);

        var close = new Button { Content = "\u2715" };
        close.Classes.Add("tabclose");
        AutomationProperties.SetName(close, $"Close {title}");
        close.Click += (_, _) => TabCloseRequested?.Invoke(id);

        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        content.Children.Add(select);
        content.Children.Add(close);

        var container = new Border { Child = content };
        container.Classes.Add("tabitem");

        _tabs[id] = new TabEntry(container, titleBlock, dirty, select, close);
        _order.Add(id);
        Children.Add(container);
        IsVisible = true;

        SetSelected(id, raise: true);
    }

    internal void SetDirty(string id, bool dirty)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (_tabs.TryGetValue(id, out var tab))
        {
            tab.Dirty.IsVisible = dirty;
        }
    }

    public void Close(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (!_tabs.Remove(id, out var entry))
        {
            return;
        }

        Children.Remove(entry.Container);
        _order.Remove(id);
        IsVisible = _order.Count > 0;

        if (string.Equals(_selectedId, id, StringComparison.Ordinal))
        {
            var next = _order.Count > 0 ? _order[^1] : null;
            SetSelected(next, raise: next is not null);
        }
    }

    private void SetSelected(string? id, bool raise)
    {
        _selectedId = id;

        foreach (var (key, tab) in _tabs)
        {
            if (string.Equals(key, id, StringComparison.Ordinal))
            {
                tab.Container.Classes.Add("active");
            }
            else
            {
                tab.Container.Classes.Remove("active");
            }
        }

        if (raise && id is not null)
        {
            TabSelected?.Invoke(id);
        }
    }

    private sealed record TabEntry(Border Container, TextBlock Title, TextBlock Dirty, Button Select, Button Close);
}
