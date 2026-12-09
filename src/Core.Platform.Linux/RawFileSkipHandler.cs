// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.IO.Walking;

namespace Core.Platform.Linux;

public delegate void RawFileSkipHandler(ReadOnlySpan<byte> relativePath, WalkSkipReason reason);

