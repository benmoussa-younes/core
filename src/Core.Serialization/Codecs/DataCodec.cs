// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using Core.Results;
using Core.Serialization.Codecs.Csv;
using Core.Serialization.Codecs.Ini;
using Core.Serialization.Codecs.Json;
using Core.Serialization.Documents;

namespace Core.Serialization.Codecs;

internal static class DataCodec
{
    internal static bool IsSupported(DataFormat format) =>
        format is DataFormat.Json or DataFormat.Csv or DataFormat.Ini;

    internal static Result<DataDocument> Read(DataFormat format, ReadOnlySpan<byte> utf8) => format switch
    {
        DataFormat.Csv => CsvDataReader.Read(utf8),
        DataFormat.Ini => IniDataReader.Read(utf8),
        _ => JsonDataReader.Read(utf8),
    };

    internal static Result<bool> Write(DataFormat format, DataDocument document, IBufferWriter<byte> writer) => format switch
    {
        DataFormat.Csv => CsvDataWriter.Write(document, writer),
        DataFormat.Ini => IniDataWriter.Write(document, writer),
        _ => JsonDataWriter.Write(document, writer),
    };
}
