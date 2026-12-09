// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Core.Mvp.Services;
using Core.UI.Hosting;

namespace Core.UI.Platform;

public sealed class TopLevelClipboardService : IClipboardService
{
    private readonly IClipboard? _clipboard;

    public TopLevelClipboardService(IClipboard? clipboard)
    {
        _clipboard = clipboard;
    }

    public async ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();
        UiServices.Dispatcher.VerifyAccess();

        if (_clipboard is null)
        {
            return;
        }

        await _clipboard.SetTextAsync(text).ConfigureAwait(true);
    }

    public async ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UiServices.Dispatcher.VerifyAccess();

        return _clipboard is null ? null : await _clipboard.TryGetTextAsync().ConfigureAwait(true);
    }

    public async ValueTask SetImageAsync(byte[] png, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(png);
        cancellationToken.ThrowIfCancellationRequested();
        UiServices.Dispatcher.VerifyAccess();

        if (_clipboard is null)
        {
            return;
        }

        using var stream = new MemoryStream(png, writable: false);

        var bitmap = new Bitmap(stream);
        await _clipboard.SetBitmapAsync(bitmap).ConfigureAwait(true);
    }

    public async ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UiServices.Dispatcher.VerifyAccess();

        if (_clipboard is null)
        {
            return null;
        }

        var bitmap = await _clipboard.TryGetBitmapAsync().ConfigureAwait(true);

        if (bitmap is null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }
}
