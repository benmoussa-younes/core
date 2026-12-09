// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Runtime.InteropServices;


namespace Core.Platform.Linux;

public sealed class LinuxDirectoryReader : IDirectoryReader
{
    private const int BufferSize = 1 << 15;

    private readonly LinuxDirectoryHandle _handle;
    private byte[]? _buffer;
    private int _length;
    private int _offset;
    private bool _finished;
    private bool _disposed;

    internal LinuxDirectoryReader(LinuxDirectoryHandle handle)
    {
        _handle = handle;
        _buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
    }

    public unsafe bool TryRead(out LinuxDirectoryEntry entry)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        while (true)
        {
            if (_offset < _length)
            {
                fixed (byte* buffer = _buffer)
                {
                    if (DirectoryRecordParser.TryReadRecord(new ReadOnlySpan<byte>(buffer, _length), ref _offset, out entry))
                    {
                        return true;
                    }
                }
            }

            if (_finished)
            {
                entry = default;
                return false;
            }

            if (_handle.IsDisposed)
            {
                throw new IOException("Unable to read the directory stream: the directory handle is disposed.");
            }

            int read;

            fixed (byte* buffer = _buffer)
            {
                while (true)
                {
                    read = Interop.GetDents64(_handle.FileDescriptor, buffer, BufferSize);

                    if (read >= 0 || Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                    {
                        break;
                    }
                }
            }

            if (read < 0)
            {
                throw new IOException($"Unable to read the directory stream (errno {(int)LinuxFileSystem.LastError}).");
            }

            if (read == 0)
            {
                _finished = true;
                entry = default;
                return false;
            }

            _length = read;
            _offset = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _length = 0;
        _offset = 0;

        var buffer = _buffer;

        if (buffer is not null)
        {
            _buffer = null;
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    bool IDirectoryReader.TryRead(out DirectoryEntry entry)
    {
        var read = TryRead(out LinuxDirectoryEntry linux);
        entry = read
            ? new DirectoryEntry(linux.Name, (FileType)(byte)linux.Type, linux.IsNameValidUtf8, linux.Inode)
            : default;
        return read;
    }
}
