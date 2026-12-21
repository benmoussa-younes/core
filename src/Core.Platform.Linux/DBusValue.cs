// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

internal abstract record DBusValue
{
    public sealed record Text(string Value) : DBusValue;

    public sealed record Flag(bool Value) : DBusValue;

    public sealed record Unsigned(uint Value) : DBusValue;

    public sealed record Signed(int Value) : DBusValue;

    public sealed record Path(string Value) : DBusValue;

    public sealed record TextArray(IReadOnlyList<string> Values) : DBusValue;

    public sealed record Dictionary(IReadOnlyDictionary<string, DBusValue> Entries) : DBusValue;

    public sealed record Structure(IReadOnlyList<DBusValue> Fields) : DBusValue;

    public sealed record Empty : DBusValue;
}
