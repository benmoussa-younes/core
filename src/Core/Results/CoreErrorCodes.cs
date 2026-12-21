// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Results;

public static class CoreErrorCodes
{
    public const string ByteSizeInvalid = "bytesize.invalid";

    public const string HostStateUnwritable = "host.state_unwritable";

    public const string HostSocketPathInvalid = "host.socket_path_invalid";

    public const string HostRuntimeDirectoryUnset = "host.runtime_dir_unset";

    public const string HostInvalidOptions = "host.invalid_options";

    public const string HostPlatformRequired = "host.platform_required";

    public const string DbusUnavailable = "dbus.unavailable";

    public const string DbusUnsupported = "dbus.unsupported";

    public const string DbusTimeout = "dbus.timeout";

    public const string DbusFailed = "dbus.failed";

    public const string BackgroundDenied = "background.denied";

    public const string BackgroundInvalidRequest = "background.invalid_request";

    public const string BackgroundUnavailable = "background.unavailable";

    public const string NotificationUnavailable = "notification.unavailable";

    public const string ExecutionNotFound = "execution.not_found";

    public const string ExecutionStartFailed = "execution.start_failed";

    public const string IoCommitFailed = "io.commit_failed";

    public const string IoSymbolicLinkTarget = "io.symbolic_link_target";

    public const string IoUnreadable = "io.unreadable";

    public const string PathPatternInvalid = "pathpattern.invalid";

    public const string PathsInvalidComponent = "paths.invalid_component";

    public const string PlatformDirectoryOpenFailed = "platform.directory_open_failed";

    public const string SerializationInvalidDocument = "serialization.invalid_document";

    public const string SerializationDepthExceeded = "serialization.depth_exceeded";

    public const string SerializationMissing = "serialization.missing";

    public const string SerializationTooLarge = "serialization.too_large";

    public const string SerializationTooManyColumns = "serialization.too_many_columns";

    public const string DataEmpty = "data.empty";

    public const string DataNotNumeric = "data.not_numeric";

    public const string DataOverflow = "data.overflow";

    public const string DataInvalidJoin = "data.invalid_join";

    public const string DataInvalidProjection = "data.invalid_projection";

    public const string DataInvalidSort = "data.invalid_sort";

    public const string LinkInvalid = "link.invalid";

    public const string LinkLaunchFailed = "link.launch_failed";

    public const string SerializationSyntax = "serialization.syntax";

    public const string SerializationUnevenRow = "serialization.uneven_row";

    public const string SerializationUnreadable = "serialization.unreadable";

    public const string SerializationUnsupportedFormat = "serialization.unsupported_format";

    public const string SerializationUnwritable = "serialization.unwritable";

    public const string TextInvalidUtf8 = "text.invalid_utf8";

    public const string TextTooLarge = "text.too_large";

    public const string TextUnwritable = "text.unwritable";

    public const string UnixMemoryLockFailed = "unix.mlock";

    public const string UnixPipeFailed = "unix.pipe";

    public const string UnixSpawnFailed = "unix.spawn";

    public const string UnixTerminalFailed = "unix.termios";

    public const string ValidationRequired = "validation.required";

    public const string ValidationTooLong = "validation.too_long";

    public const string ValidationPort = "validation.port";

    public const string UnitsInvalid = "units.invalid";

    public const string XdgHomeUnset = "xdg.home_unset";
}
