// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform.Linux.Tests;

internal sealed class FakeDBusSession : ILinuxDBusSession
{
    private readonly List<Subscription> _subscriptions = [];

    public string? UniqueName { get; set; } = ":1.42";

    public CoreError? UniqueNameError { get; set; }

    public List<DBusMethodCall> Calls { get; } = [];

    public List<DBusMatchRule> Rules { get; } = [];

    public List<TimeSpan> UniqueNameTimeouts { get; } = [];

    public List<TimeSpan> CallTimeouts { get; } = [];

    public List<TimeSpan> SubscribeTimeouts { get; } = [];

    public Func<DBusMethodCall, Result<DBusValue>>? CallHandler { get; set; }

    public Func<DBusMethodCall, CancellationToken, ValueTask<Result<DBusValue>>>? AsyncCallHandler { get; set; }

    public Func<DBusMatchRule, CoreError?>? SubscribeFailure { get; set; }

    public int DisposedSubscriptions { get; private set; }

    public int ActiveSubscriptions => _subscriptions.Count;

    public bool Disposed { get; private set; }

    public ValueTask<Result<string>> GetUniqueNameAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        UniqueNameTimeouts.Add(timeout);

        if (Disposed)
        {
            return ValueTask.FromResult(Result<string>.Failure(Unavailable()));
        }

        if (UniqueNameError is { } error)
        {
            return ValueTask.FromResult(Result<string>.Failure(error));
        }

        return ValueTask.FromResult(
            string.IsNullOrWhiteSpace(UniqueName)
                ? Result<string>.Failure(Unavailable())
                : Result<string>.Success(UniqueName));
    }

    public ValueTask<Result<DBusValue>> CallAsync(
        DBusMethodCall call,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        Calls.Add(call);
        CallTimeouts.Add(timeout);

        if (Disposed)
        {
            return ValueTask.FromResult(Result<DBusValue>.Failure(Unavailable()));
        }

        if (AsyncCallHandler is { } asyncHandler)
        {
            return InvokeAsync(asyncHandler, call, timeout, cancellationToken);
        }

        var result = CallHandler?.Invoke(call)
            ?? Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "No handler."));
        return ValueTask.FromResult(result);
    }

    public ValueTask<Result<IDisposable>> SubscribeAsync(
        DBusMatchRule rule,
        Action<DBusValue> handler,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        Rules.Add(rule);
        SubscribeTimeouts.Add(timeout);

        if (Disposed)
        {
            return ValueTask.FromResult(Result<IDisposable>.Failure(Unavailable()));
        }

        var failure = SubscribeFailure?.Invoke(rule);
        if (failure is not null)
        {
            return ValueTask.FromResult(Result<IDisposable>.Failure(failure));
        }

        var subscription = new Subscription(this, rule, handler);
        _subscriptions.Add(subscription);
        return ValueTask.FromResult(Result<IDisposable>.Success(subscription));
    }

    private static async ValueTask<Result<DBusValue>> InvokeAsync(
        Func<DBusMethodCall, CancellationToken, ValueTask<Result<DBusValue>>> handler,
        DBusMethodCall call,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            return await handler(call, cancellationToken)
                .AsTask()
                .WaitAsync(timeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out."));
        }
    }

    public void Emit(string interfaceName, string member, DBusValue body)
    {
        foreach (var subscription in _subscriptions.ToArray())
        {
            if (!subscription.Disposed &&
                string.Equals(subscription.Rule.Interface, interfaceName, StringComparison.Ordinal) &&
                string.Equals(subscription.Rule.Member, member, StringComparison.Ordinal))
            {
                subscription.Handler(body);
            }
        }
    }

    public void EmitPath(string path, string interfaceName, string member, DBusValue body)
    {
        foreach (var subscription in _subscriptions.ToArray())
        {
            if (!subscription.Disposed &&
                string.Equals(subscription.Rule.Path, path, StringComparison.Ordinal) &&
                string.Equals(subscription.Rule.Interface, interfaceName, StringComparison.Ordinal) &&
                string.Equals(subscription.Rule.Member, member, StringComparison.Ordinal))
            {
                subscription.Handler(body);
            }
        }
    }

    public void Dispose()
    {
        if (Disposed)
        {
            return;
        }

        Disposed = true;
        foreach (var subscription in _subscriptions.ToArray())
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
    }

    private void Detach(Subscription subscription)
    {
        if (_subscriptions.Remove(subscription))
        {
            DisposedSubscriptions++;
        }
    }

    private static CoreError Unavailable() =>
        new(CoreErrorCodes.DbusUnavailable, "The session bus is not available.");

    private sealed class Subscription : IDisposable
    {
        private readonly FakeDBusSession _owner;
        private int _disposed;

        public Subscription(FakeDBusSession owner, DBusMatchRule rule, Action<DBusValue> handler)
        {
            _owner = owner;
            Rule = rule;
            Handler = handler;
        }

        public DBusMatchRule Rule { get; }

        public Action<DBusValue> Handler { get; }

        public bool Disposed => Volatile.Read(ref _disposed) != 0;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _owner.Detach(this);
        }
    }
}
