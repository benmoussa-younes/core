// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.Dialogs;

public static class LegalNotice
{
    public const string LicenseName = "GNU LGPL v3.0 or later";

    public static Uri LicenseUrl { get; } = new("https://www.gnu.org/licenses/lgpl-3.0.html");

    public static string Copyright(int year, string holder, string email)
    {
        ArgumentNullException.ThrowIfNull(holder);
        ArgumentNullException.ThrowIfNull(email);

        return $"Copyright (C) {year} {holder} <{email}>";
    }

    public static string Gpl(int year, string holder, string email) => Lgpl(year, holder, email);

    public static string Lgpl(int year, string holder, string email)
    {
        var separator = string.Concat(Environment.NewLine, Environment.NewLine);

        return string.Join(
            separator,
            Copyright(year, holder, email),
            "This library is free software: you can redistribute it and/or modify it under the terms " +
            "of the GNU Lesser General Public License as published by the Free Software Foundation, " +
            "either version 3 of the License, or (at your option) any later version.",
            "This library is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; " +
            "without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. " +
            "See the GNU Lesser General Public License for more details.");
    }
}
