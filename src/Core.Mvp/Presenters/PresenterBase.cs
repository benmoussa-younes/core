// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Models;
using Core.Mvp.Views;
using Core.Results;

namespace Core.Mvp.Presenters;

public abstract class PresenterBase<TView> : IPresenter<TView>, IViewPresenter
    where TView : class, IView
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _initialization;
    private Task? _activation;
    private bool _initialized;
    private bool _active;
    private int _busy;
    private int _disposed;

    protected PresenterBase(TView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        View = view;
    }

    public TView View { get; }

    public bool IsBusy => Volatile.Read(ref _busy) > 0;

    public bool IsInitialized
    {
        get
        {
            lock (_gate)
            {
                return _initialized;
            }
        }
    }

    public bool IsActive
    {
        get
        {
            lock (_gate)
            {
                return _active;
            }
        }
    }

    IView IViewPresenter.View => View;

    public ValueTask InitializeAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        lock (_gate)
        {
            if (_initialized)
            {
                return ValueTask.CompletedTask;
            }

            if (_initialization is null ||
                _initialization.IsFaulted ||
                _initialization.IsCanceled)
            {
                _initialization = InitializeCoreAsync(cancellationToken);
            }

            return new ValueTask(_initialization);
        }
    }

    public ValueTask ActivateAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        Task activation;

        lock (_gate)
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Initialize the presenter before activating it.");
            }

            if (_active)
            {
                return ValueTask.CompletedTask;
            }

            _active = true;
            activation = ActivateCoreAsync(cancellationToken);
            _activation = activation;
        }

        return new ValueTask(activation);
    }

    public ValueTask DeactivateAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        lock (_gate)
        {
            if (!_active)
            {
                return ValueTask.CompletedTask;
            }

            _active = false;
        }

        return DeactivateCoreAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _lifetime.Cancel();

        Task? initialization;
        Task? activation;

        lock (_gate)
        {
            initialization = _initialization;
            activation = _activation;
        }

        if (initialization is not null)
        {
            try
            {
                await initialization.ConfigureAwait(true);
            }
            catch
            {
            }
        }

        if (activation is not null)
        {
            try
            {
                await activation.ConfigureAwait(true);
            }
            catch
            {
            }
        }

        bool active;

        lock (_gate)
        {
            active = _active;
            _active = false;
        }

        try
        {
            if (active)
            {
                await OnDeactivateAsync(CancellationToken.None).ConfigureAwait(true);
            }
        }
        finally
        {
            if (Volatile.Read(ref _busy) > 0)
            {
                Interlocked.Exchange(ref _busy, 0);
                View.SetBusy(false);
            }

            await OnDisposeAsync().ConfigureAwait(true);
            _lifetime.Dispose();
            GC.SuppressFinalize(this);
        }
    }

    protected ValueTask RunGuardedAsync(
        Func<CancellationToken, ValueTask<Result<Unit>>> operation,
        CancellationToken cancellationToken)
    {
        return RunGuardedAsync(operation, static _ => { }, cancellationToken);
    }

    protected async ValueTask RunGuardedAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        Action<T> apply,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(apply);
        ThrowIfDisposed();

        EnterBusy();

        try
        {
            var result = await operation(cancellationToken);

            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            if (result.TryGetValue(out var value))
            {
                apply(value);
            }
            else
            {
                View.ShowError(result.Error);
            }
        }
        finally
        {
            ExitBusy();
        }
    }

    protected async ValueTask<Result<T>> RunGuardedAsync<T>(
        Func<CancellationToken, ValueTask<Result<T>>> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ThrowIfDisposed();

        EnterBusy();

        try
        {
            var result = await operation(cancellationToken);

            if (result.IsFailure && Volatile.Read(ref _disposed) == 0)
            {
                View.ShowError(result.Error);
            }

            return result;
        }
        finally
        {
            ExitBusy();
        }
    }

    protected void SetBusy(bool busy)
    {
        if (busy)
        {
            EnterBusy();
        }
        else
        {
            ExitBusy();
        }
    }

    private async Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);

        await OnInitializeAsync(linked.Token).ConfigureAwait(true);

        lock (_gate)
        {
            _initialized = true;
        }
    }

    private async Task ActivateCoreAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                _lifetime.Token);

            await OnActivateAsync(linked.Token).ConfigureAwait(true);
        }
        catch
        {
            lock (_gate)
            {
                _active = false;
            }

            throw;
        }
    }

    private async ValueTask DeactivateCoreAsync(CancellationToken cancellationToken)
    {
        await OnDeactivateAsync(cancellationToken).ConfigureAwait(true);
    }

    private void EnterBusy()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        if (Interlocked.Increment(ref _busy) == 1)
        {
            View.SetBusy(true);
        }
    }

    private void ExitBusy()
    {
        var remaining = Interlocked.Decrement(ref _busy);

        if (remaining == 0)
        {
            if (Volatile.Read(ref _disposed) == 0)
            {
                View.SetBusy(false);
            }

            return;
        }

        if (remaining < 0)
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

    protected virtual ValueTask OnInitializeAsync(CancellationToken cancellationToken)
    {
        return ValueTask.CompletedTask;
    }

    protected virtual ValueTask OnActivateAsync(CancellationToken cancellationToken)
    {
        return ValueTask.CompletedTask;
    }

    protected virtual ValueTask OnDeactivateAsync(CancellationToken cancellationToken)
    {
        return ValueTask.CompletedTask;
    }

    protected virtual ValueTask OnDisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
