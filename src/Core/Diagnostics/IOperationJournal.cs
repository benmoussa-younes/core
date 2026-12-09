// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Diagnostics;

public interface IOperationJournal : IDisposable
{
    void Record(string operation, string message);
}
