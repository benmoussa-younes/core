// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Text;
using Core.IO.Files;
using Core.Platform;
using Core.Primitives;

namespace Core.IO.Walking;

public sealed class DirectoryWalker
{
    private const int MaximumNameBytes = 256;

    private static readonly string[] PseudoFileSystems = ["/proc", "/sys", "/dev", "/run"];

    private readonly WalkOptions _options;
    private readonly IFileSystem _fileSystem;

    public DirectoryWalker(WalkOptions options, IFileSystem fileSystem)
    {
        ArgumentNullException.ThrowIfNull(options.Includes);
        ArgumentNullException.ThrowIfNull(options.Excludes);
        ArgumentNullException.ThrowIfNull(fileSystem);

        _options = options;
        _fileSystem = fileSystem;
    }

    public IEnumerable<WalkEntry> Walk(string root)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);

        var rootFull = Path.GetFullPath(root);
        var rootName = Path.GetFileName(rootFull);

        if (!_options.IncludePseudoFilesystems && IsPseudoFileSystem(rootFull))
        {
            yield return new WalkEntry(
                rootName.Length == 0 ? "root" : rootName,
                rootFull,
                WalkEntryKind.Skipped,
                WalkSkipReason.PseudoFilesystem);
            yield break;
        }

        if (_fileSystem.TryStat(rootFull, out var status))
        {
            if (status.Type != FileType.Directory)
            {
                yield return new WalkEntry(rootName, rootFull, WalkEntryKind.File, null);
                yield break;
            }
        }
        else
        {
            yield return new WalkEntry(rootName, rootFull, WalkEntryKind.Skipped, WalkSkipReason.Unreadable);
            yield break;
        }

        if (!_fileSystem.TryOpenDirectory(rootFull, out var handle) || handle is null)
        {
            yield return new WalkEntry(".", rootFull, WalkEntryKind.Skipped, WalkSkipReason.Unreadable);
            yield break;
        }

        using (handle)
        {
            foreach (var entry in WalkDirectory(handle, rootFull, string.Empty, 0, new List<(ulong Device, ulong Inode)>()))
            {
                yield return entry;
            }
        }
    }

    private static DirectoryEntry[] ReadEntries(IDirectoryHandle handle, out int count)
    {
        var buffer = ArrayPool<DirectoryEntry>.Shared.Rent(64);
        count = 0;

        try
        {
            using var reader = handle.Enumerate();

            while (reader.TryRead(out var entry))
            {
                if (count == buffer.Length)
                {
                    var grown = ArrayPool<DirectoryEntry>.Shared.Rent(buffer.Length * 2);
                    Array.Copy(buffer, grown, count);
                    ArrayPool<DirectoryEntry>.Shared.Return(buffer);
                    buffer = grown;
                }

                buffer[count++] = entry;
            }
        }
        catch (IOException)
        {
            ArrayPool<DirectoryEntry>.Shared.Return(buffer);
            throw;
        }

        return buffer;
    }

    internal static int EncodeName(string name, byte[] buffer)
    {
        var required = Encoding.UTF8.GetByteCount(name) + 1;

        if (required > buffer.Length)
        {
            throw new InvalidOperationException(
                $"The directory entry name needs {required} bytes, more than the {buffer.Length}-byte name buffer.");
        }

        var written = Encoding.UTF8.GetBytes(name, buffer);
        buffer[written] = 0;
        return written + 1;
    }

    internal static FileType ResolveType(
        IDirectoryHandle handle,
        ReadOnlySpan<byte> nullTerminatedName,
        FileType type)
    {
        if (type != FileType.Unknown)
        {
            return type;
        }

        return handle.TryStatAt(nullTerminatedName, followSymbolicLinks: false, out var resolved)
            ? resolved.Type
            : FileType.Unknown;
    }

    internal static bool IsPseudoFileSystem(string fullPath)
    {
        foreach (var pseudo in PseudoFileSystems)
        {
            if (string.Equals(fullPath, pseudo, StringComparison.Ordinal))
            {
                return true;
            }

            if (fullPath.Length > pseudo.Length &&
                fullPath[pseudo.Length] == '/' &&
                fullPath.StartsWith(pseudo, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Matches(IReadOnlyList<PathPattern> patterns, string path)
    {
        for (var index = 0; index < patterns.Count; index++)
        {
            if (patterns[index].IsMatch(path.AsSpan()))
            {
                return true;
            }
        }

        return false;
    }

    internal IEnumerable<WalkEntry> WalkDirectory(
        IDirectoryHandle handle,
        string directoryPath,
        string relativeDirectory,
        int depth,
        List<(ulong Device, ulong Inode)> ancestors)
    {
        var isRoot = relativeDirectory.Length == 0;
        var displayRelative = isRoot ? "." : relativeDirectory;
        var added = false;
        var directoryDevice = 0UL;
        var deviceKnown = false;

        if (handle.TryGetStatus(out var status))
        {
            directoryDevice = status.Device;
            deviceKnown = true;
            var identity = (Device: status.Device, Inode: status.Inode);

            if (ancestors.Contains(identity))
            {
                yield return new WalkEntry(displayRelative, directoryPath, WalkEntryKind.Skipped, WalkSkipReason.Cycle);
                yield break;
            }

            ancestors.Add(identity);
            added = true;
        }

        try
        {
            DirectoryEntry[]? entries;
            int entryCount;

            try
            {
                entries = ReadEntries(handle, out entryCount);
            }
            catch (IOException)
            {
                entries = null;
                entryCount = 0;
            }

            if (entries is null)
            {
                yield return new WalkEntry(displayRelative, directoryPath, WalkEntryKind.Skipped, WalkSkipReason.Unreadable);
                yield break;
            }

            entries.AsSpan(0, entryCount).Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));

            var nameBuffer = ArrayPool<byte>.Shared.Rent(MaximumNameBytes);

            try
            {
                for (var entryIndex = 0; entryIndex < entryCount; entryIndex++)
                {
                    var item = entries[entryIndex];
                    var relative = isRoot ? item.Name : string.Concat(relativeDirectory, "/", item.Name);
                    var entryPath = Path.Combine(directoryPath, item.Name);

                    var pseudoFileSystem = isRoot &&
                        !_options.IncludePseudoFilesystems &&
                        IsPseudoFileSystem(entryPath);

                    if (!pseudoFileSystem && Matches(_options.Excludes, relative))
                    {
                        continue;
                    }

                    var entryDepth = depth + 1;

                    if (!item.IsNameValidUtf8)
                    {
                        yield return new WalkEntry(relative, entryPath, WalkEntryKind.Skipped, WalkSkipReason.NonUtf8);
                        continue;
                    }

                    var nameLength = EncodeName(item.Name, nameBuffer);
                    var name = nameBuffer.AsSpan(0, nameLength);
                    var type = ResolveType(handle, name, item.Type);

                    if (type == FileType.SymbolicLink)
                    {
                        if (!_options.FollowSymbolicLinks)
                        {
                            yield return new WalkEntry(relative, entryPath, WalkEntryKind.Skipped, WalkSkipReason.SymbolicLink);
                            continue;
                        }

                        if (handle.TryStatAt(name, followSymbolicLinks: true, out var target) &&
                            target.Type == FileType.Directory)
                        {
                            if (DepthAllowsDirectory(entryDepth))
                            {
                                if (handle.TryOpenDirectory(name, followSymbolicLinks: true, out var linked))
                                {
                                    using (linked)
                                    {
                                        foreach (var child in WalkDirectory(linked!, entryPath, relative, entryDepth, ancestors))
                                        {
                                            yield return child;
                                        }
                                    }
                                }
                                else
                                {
                                    yield return new WalkEntry(relative, entryPath, WalkEntryKind.Skipped, WalkSkipReason.Unreadable);
                                }
                            }

                            continue;
                        }

                    }
                    else if (type == FileType.Directory)
                    {
                        if (pseudoFileSystem)
                        {
                            yield return new WalkEntry(relative, entryPath, WalkEntryKind.Skipped, WalkSkipReason.PseudoFilesystem);
                            continue;
                        }

                        if (DepthAllowsDirectory(entryDepth))
                        {
                            if (handle.TryOpenDirectory(name, followSymbolicLinks: false, out var child))
                            {
                                using (child)
                                {
                                    foreach (var descendant in WalkDirectory(child!, entryPath, relative, entryDepth, ancestors))
                                    {
                                        yield return descendant;
                                    }
                                }
                            }
                            else
                            {
                                yield return new WalkEntry(relative, entryPath, WalkEntryKind.Skipped, WalkSkipReason.Unreadable);
                            }
                        }

                        continue;
                    }

                    if (!DepthAllowsFile(entryDepth) ||
                        (_options.Includes.Count > 0 && !Matches(_options.Includes, relative)))
                    {
                        continue;
                    }

                    yield return new WalkEntry(
                        relative,
                        entryPath,
                        WalkEntryKind.File,
                        null,
                        deviceKnown && item.Inode != 0
                            ? new FileIdentity(directoryDevice, item.Inode)
                            : FileIdentity.Unknown);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(nameBuffer);
                ArrayPool<DirectoryEntry>.Shared.Return(entries);
            }
        }
        finally
        {
            if (added)
            {
                ancestors.RemoveAt(ancestors.Count - 1);
            }
        }
    }

    private bool DepthAllowsDirectory(int entryDepth)
    {
        return _options.MaximumDepth == 0 || entryDepth < _options.MaximumDepth;
    }

    private bool DepthAllowsFile(int entryDepth)
    {
        return _options.MaximumDepth == 0 || entryDepth <= _options.MaximumDepth;
    }
}
