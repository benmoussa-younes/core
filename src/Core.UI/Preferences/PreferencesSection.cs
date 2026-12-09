// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Controls;

namespace Core.UI.Preferences;

public sealed record PreferencesSection(string Title, Control Content);
