// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform.Linux.Tests;

internal sealed class FakeDBusSession : ILinuxDBusSession
{
    private readonly List<(DBusMatchRule Rule, Action<DBusValue> Handler)> _subscriptions = [];

    public string? UniqueName { get; set; } = ":1.42";

    public List<DBusMethodCall> Calls { get; } = [];

    public List<DBusMatchRule> Rules { get; } = [];

    public Func<DBusMethodCall, Result<DBusValue>>? CallHandler { get; set; }

    public Func<DBusMatchRule, CoreError?>? SubscribeFailure { get; set; }

    public int DisposedSubscriptions { get; private set; }

    public bool Disposed { get; private set; }

    public ValueTask<Result<string>> GetUniqueNameAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(
            string.IsNullOrWhiteSpace(UniqueName)
                ? Result<string>.Failure(new CoreError(CoreErrorCodes.DbusUnavailable, "No unique name."))
                : Result<string>.Success(UniqueName));
    }

    public ValueTask<Result<DBusValue>> CallAsync(
        DBusMethodCall call,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        Calls.Add(call);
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
        var failure = SubscribeFailure?.Invoke(rule);
        if (failure is not null)
        {
            return ValueTask.FromResult(Result<IDisposable>.Failure(failure));
        }

        _subscriptions.Add((rule, handler));
        return ValueTask.FromResult(Result<IDisposable>.Success(new Subscription(this)));
    }

    public void Emit(string interfaceName, string member, DBusValue body)
    {
        foreach (var subscription in _subscriptions.ToArray())
        {
            if (string.Equals(subscription.Rule.Interface, interfaceName, StringComparison.Ordinal) &&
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
            if (string.Equals(subscription.Rule.Path, path, StringComparison.Ordinal) &&
                string.Equals(subscription.Rule.Interface, interfaceName, StringComparison.Ordinal) &&
                string.Equals(subscription.Rule.Member, member, StringComparison.Ordinal))
            {
                subscription.Handler(body);
            }
        }
    }

    public void Dispose()
    {
        Disposed = true;
    }

    private sealed class Subscription : IDisposable
    {
        private readonly FakeDBusSession _owner;
        private int _disposed;

        public Subscription(FakeDBusSession owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _owner.DisposedSubscriptions++;
            }
        }
    }
}
