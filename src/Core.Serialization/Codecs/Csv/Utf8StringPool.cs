// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;

namespace Core.Serialization.Codecs.Csv;

internal sealed class Utf8StringPool
{
    private readonly int _capacity;
    private readonly Dictionary<ulong, (string Text, byte[] Bytes)> _entries = [];

    internal Utf8StringPool(int capacity)
    {
        _capacity = capacity;
    }

    internal string Get(ReadOnlySpan<byte> utf8)
    {
        if (_entries.Count < _capacity)
        {
            var hash = Hash(utf8);

            if (_entries.TryGetValue(hash, out var entry) && entry.Bytes.AsSpan().SequenceEqual(utf8))
            {
                return entry.Text;
            }

            var text = Encoding.UTF8.GetString(utf8);
            _entries[hash] = (text, utf8.ToArray());

            return text;
        }

        return Encoding.UTF8.GetString(utf8);
    }

    private static ulong Hash(ReadOnlySpan<byte> utf8)
    {
        var hash = 14695981039346656037UL;

        foreach (var value in utf8)
        {
            hash = (hash ^ value) * 1099511628211UL;
        }

        return hash;
    }
}
