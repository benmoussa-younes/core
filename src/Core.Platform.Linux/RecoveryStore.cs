// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using Core.Primitives;
using Core.Results;
using Core.Text;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class RecoveryStore
{
    public const string Suffix = ".recovery";

    private readonly TextFileStore _store;

    public RecoveryStore(TextFileStore? store = null)
    {
        _store = store ?? new TextFileStore();
    }

    public static string PathFor(string documentPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentPath);

        return string.Concat(documentPath, Suffix);
    }

    public Result<TextDocument?> Load(string documentPath)
    {
        var path = PathFor(documentPath);

        if (!File.Exists(path))
        {
            return Result<TextDocument?>.Success(null);
        }

        var read = _store.ReadNoFollow(path);

        return read.TryGetValue(out var document)
            ? Result<TextDocument?>.Success(document)
            : Result<TextDocument?>.Failure(read.Error);
    }

    public Result<string> Save(string documentPath, TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        return _store.Write(PathFor(documentPath), document);
    }

    public static Result<bool> Clear(string documentPath)
    {
        var path = PathFor(documentPath);

        try
        {
            File.Delete(path);
            return Result<bool>.Success(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Result<bool>.Failure(new CoreError(
                CoreErrorCodes.TextUnwritable,
                $"The recovery file '{PathRedaction.ForMessage(path)}' could not be removed: {exception.Message}"));
        }
    }
}
