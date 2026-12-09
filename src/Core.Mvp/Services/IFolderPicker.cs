// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IFolderPicker
{
    ValueTask<string?> PickFolderAsync(
        FolderPickerOptions options,
        CancellationToken cancellationToken = default);
}
