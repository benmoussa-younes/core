// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;

namespace Core.UI.Dialogs;

public sealed record AboutInfo(
    string ProductName,
    string Version,
    string Notice,
    Uri SourceUrl,
    string LicenseName = LegalNotice.LicenseName,
    Uri? LicenseUrl = null,
    IImage? Icon = null);
