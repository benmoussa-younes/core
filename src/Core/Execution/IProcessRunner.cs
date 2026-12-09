// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Execution;

public interface IProcessRunner
{
    Task<Result<ProcessResult>> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default);
}
