// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public enum LinuxErrno
{
    None = 0,

    OperationNotPermitted = 1,

    NoEntry = 2,

    NoSuchProcess = 3,

    Interrupted = 4,

    InputOutput = 5,

    ArgumentListTooLong = 7,

    ExecFormatError = 8,

    BadFileDescriptor = 9,

    NoChild = 10,

    TryAgain = 11,

    OutOfMemory = 12,

    PermissionDenied = 13,

    BadAddress = 14,

    Busy = 16,

    AlreadyExists = 17,

    NotDirectory = 20,

    IsDirectory = 21,

    InvalidArgument = 22,

    FileTableOverflow = 23,

    TooManyOpenFiles = 24,

    NotATty = 25,

    TextFileBusy = 26,

    NoSpaceLeft = 28,

    ReadOnlyFileSystem = 30,

    BrokenPipe = 32,

    NameTooLong = 36,

    FunctionNotImplemented = 38,

    TooManySymbolicLinks = 40,

    Overflow = 75,

    MessageTooLong = 90,

    ProtocolNotAvailable = 92,

    NotConnected = 107,
}
