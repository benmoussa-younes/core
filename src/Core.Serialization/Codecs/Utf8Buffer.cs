// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Text;
using Core.Results;

namespace Core.Serialization.Codecs;

internal static class Utf8Buffer
{
    internal static Result<byte[]> ToUtf8Bytes<TState>(
        TState state,
        Func<TState, IBufferWriter<byte>, Result<bool>> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var result = write(state, buffer);

        return result.IsSuccess
            ? Result<byte[]>.Success(buffer.WrittenSpan.ToArray())
            : Result<byte[]>.Failure(result.Error);
    }

    internal static void Write(IBufferWriter<byte> writer, string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        var length = Encoding.UTF8.GetByteCount(text);
        var span = writer.GetSpan(length);
        Encoding.UTF8.GetBytes(text, span);
        writer.Advance(length);
    }

    internal static void WriteByte(IBufferWriter<byte> writer, byte value)
    {
        var span = writer.GetSpan(1);
        span[0] = value;
        writer.Advance(1);
    }
}
