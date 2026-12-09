// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;

namespace Core.Mvp.Services;

public sealed class JsonAppearanceStore : IAppearanceStore
{
    private readonly JsonSettingsStore<AppearanceSettings> _store;

    public JsonAppearanceStore(string path, IAtomicFileWriterFactory atomicFiles, IFileSystem fileSystem)
    {
        _store = new JsonSettingsStore<AppearanceSettings>(
            path,
            AppearanceJsonContext.Default.AppearanceSettings,
            atomicFiles,
            fileSystem);
    }

    public string Path => _store.Path;

    public AppearanceSettings? Load() => _store.Load();

    public void Save(AppearanceSettings settings) => _store.Save(settings);

    public void Clear() => _store.Clear();
}
