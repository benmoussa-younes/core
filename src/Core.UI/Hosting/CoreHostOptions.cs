// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;
using Core.Platform;

namespace Core.UI.Hosting;

public sealed record CoreHostOptions(
    string Vendor,
    string Application,
    bool SingleInstance = true,
    long LogMaxBytes = 1_048_576,
    int RetainedFiles = 5,
    int CrashMaximumLines = 200,
    CorePlatform? Platform = null,
    bool IncludeUserInSingleInstanceName = true,
    CloseBehavior CloseBehavior = CloseBehavior.Quit);
