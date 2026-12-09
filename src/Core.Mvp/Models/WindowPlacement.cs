// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Models;

public sealed record WindowPlacement(double X, double Y, double Width, double Height, bool Maximized = false);
