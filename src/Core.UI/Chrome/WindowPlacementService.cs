// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Models;
using Core.Mvp.Services;
using Core.Platform;

namespace Core.UI.Chrome;

public sealed class WindowPlacementService
{
    private readonly CoreWindow _window;
    private readonly JsonSettingsStore<WindowPlacement> _store;
    private WindowPlacement? _lastWritten;

    public WindowPlacementService(
        CoreWindow window,
        string path,
        IAtomicFileWriterFactory atomicFiles,
        IFileSystem fileSystem)
        : this(window, new JsonSettingsStore<WindowPlacement>(
            path,
            WindowPlacementJsonContext.Default.WindowPlacement,
            atomicFiles,
            fileSystem))
    {
    }

    internal WindowPlacementService(CoreWindow window, JsonSettingsStore<WindowPlacement> store)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(store);

        _window = window;
        _store = store;

        window.Opened += OnOpened;
        window.Closed += OnClosed;
        window.QuitRequested += OnQuitRequested;
    }

    public void Detach()
    {
        _window.Opened -= OnOpened;
        _window.Closed -= OnClosed;
        _window.QuitRequested -= OnQuitRequested;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (_store.Load() is { } placement)
        {
            _window.ApplyPlacement(placement);
            _lastWritten = placement;
        }
    }

    private void OnClosed(object? sender, EventArgs e) => Save();

    private ValueTask OnQuitRequested()
    {
        Save();
        return ValueTask.CompletedTask;
    }

    private void Save()
    {
        var placement = _window.CapturePlacement();

        if (placement == _lastWritten)
        {
            return;
        }

        try
        {
            _store.Save(placement);
            _lastWritten = placement;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
