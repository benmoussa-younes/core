// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IFilePicker : IService
{
    ValueTask<IReadOnlyList<string>> OpenFilesAsync(FilePickerOptions options, CancellationToken cancellationToken = default);

    ValueTask<string?> SaveFileAsync(SaveFilePickerOptions options, CancellationToken cancellationToken = default);
}
