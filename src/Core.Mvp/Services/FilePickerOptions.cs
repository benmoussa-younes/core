// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public sealed record FilePickerOptions(
    string Title,
    bool AllowMultiple = false,
    IReadOnlyList<FileTypeFilter>? Filters = null);
