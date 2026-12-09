// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Core.Diagnostics;
using Core.Platform;
using Core.UI.Hosting;

namespace Core.UI.Dialogs;

public sealed class AboutDialog : CoreDialog
{
    public AboutDialog(AboutInfo info, ISystemLinkLauncher? links = null)
    {
        ArgumentNullException.ThrowIfNull(info);

        var licenseUrl = info.LicenseUrl ?? LegalNotice.LicenseUrl;

        if (!info.SourceUrl.IsAbsoluteUri)
        {
            throw new ArgumentException("The source URL must be absolute.", nameof(info));
        }

        if (licenseUrl is { IsAbsoluteUri: false })
        {
            throw new ArgumentException("The licence URL must be absolute.", nameof(info));
        }

        Title = string.Concat("About ", info.ProductName);
        Header.Icon = info.Icon;
        Width = 600;

        var identity = new TextBlock { Text = info.ProductName, Classes = { "heading" } };
        var version = new TextBlock { Text = string.Concat("Version ", info.Version), Classes = { "muted" } };
        NoticeText = new TextBlock
        {
            Text = info.Notice,
            TextWrapping = TextWrapping.Wrap,
            Classes = { "muted" },
        };

        LicenseLink = Link(info.LicenseName, licenseUrl, links);
        SourceLink = Link("Corresponding source", info.SourceUrl, links);

        var linkRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            Children = { LicenseLink, SourceLink },
        };

        var close = new Button
        {
            Content = "Close",
            Classes = { "flat" },
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        close.Click += (_, _) => Close();

        DialogContent = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(20),
            Children = { identity, version, NoticeText, linkRow, close },
        };
    }

    private static HyperlinkButton Link(string content, Uri target, ISystemLinkLauncher? links)
    {
        var link = new HyperlinkButton
        {
            Content = content,
            NavigateUri = links is null ? target : null,
            Padding = new Thickness(0),
        };

        if (links is not null)
        {
            link.Click += async (_, _) =>
            {
                var opened = await links.OpenAsync(target.AbsoluteUri).ConfigureAwait(true);

                if (opened.IsFailure)
                {
                    (Application.Current as CoreApplication)?.Diagnostics?.Logger.Log(
                        LogLevel.Warning,
                        string.Concat("The link could not open: ", opened.Error.Code, "."));
                }
            };
        }

        return link;
    }

    internal TextBlock NoticeText { get; }

    internal HyperlinkButton LicenseLink { get; }

    internal HyperlinkButton SourceLink { get; }
}
