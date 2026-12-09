// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.IO.Files;

namespace Core.Platform.Linux;

public delegate void RawFileHandler(
    ReadOnlySpan<byte> relativePath,
    int directoryDescriptor,
    ReadOnlySpan<byte> name,
    FileIdentity identity);

