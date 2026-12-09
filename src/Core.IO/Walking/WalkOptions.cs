// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Primitives;
namespace Core.IO.Walking;

public readonly struct WalkOptions
{
    public WalkOptions(
        IReadOnlyList<PathPattern> includes,
        IReadOnlyList<PathPattern> excludes,
        int maximumDepth,
        bool followSymbolicLinks)
        : this(includes, excludes, maximumDepth, followSymbolicLinks, includePseudoFilesystems: false)
    {
    }

    public WalkOptions(
        IReadOnlyList<PathPattern> includes,
        IReadOnlyList<PathPattern> excludes,
        int maximumDepth,
        bool followSymbolicLinks,
        bool includePseudoFilesystems)
    {
        ArgumentNullException.ThrowIfNull(includes);
        ArgumentNullException.ThrowIfNull(excludes);

        if (maximumDepth < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumDepth),
                maximumDepth,
                "The maximum depth must be zero (unlimited) or greater.");
        }

        Includes = includes;
        Excludes = excludes;
        MaximumDepth = maximumDepth;
        FollowSymbolicLinks = followSymbolicLinks;
        IncludePseudoFilesystems = includePseudoFilesystems;
    }

    public IReadOnlyList<PathPattern> Includes { get; }

    public IReadOnlyList<PathPattern> Excludes { get; }

    public int MaximumDepth { get; }

    public bool FollowSymbolicLinks { get; }

    public bool IncludePseudoFilesystems { get; }
}
