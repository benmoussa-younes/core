// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public sealed record ConfirmRequest(
    string Title,
    string Body = "",
    string ConfirmLabel = "OK",
    string AlternativeLabel = "",
    string CancelLabel = "Cancel",
    bool Destructive = false);
