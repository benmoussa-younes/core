// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.CompilerServices;

namespace Core.Concurrency.Tests;

public sealed class WorkerStackTests
{
    private const int FrameBytes = 1024;

    [Fact]
    public void A_large_worker_stack_survives_a_deep_recursion_a_small_one_cannot()
    {
        const int depth = 4_000;

        var small = DeepestRecursionOnAWorker(256 * 1024, depth);
        var large = DeepestRecursionOnAWorker(ConcurrencyConfiguration.DefaultWorkerStackBytes, depth);

        Assert.True(small < depth, $"a {256} KiB stack reached {small}");
        Assert.Equal(depth, large);
    }

    [Fact]
    public void The_default_stack_is_not_the_old_one_mebibyte_default()
    {
        Assert.Equal(32 * 1024 * 1024, ConcurrencyConfiguration.DefaultWorkerStackBytes);

        const int depth = 4_000;
        Assert.Equal(depth, DeepestRecursionOnAWorker(ConcurrencyConfiguration.DefaultWorkerStackBytes, depth));
        Assert.True(DeepestRecursionOnAWorker(1024 * 1024, depth) < depth);
    }

    [Fact]
    public void The_stack_size_is_the_one_the_config_asked_for()
    {
        var smallContext = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1, WorkerStackBytes = 256 * 1024 });
        var largeContext = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1, WorkerStackBytes = 16 * 1024 * 1024 });

        using (smallContext)
        using (largeContext)
        {
            Assert.Equal(256 * 1024, smallContext.Config.WorkerStackBytes);
            Assert.Equal(16 * 1024 * 1024, largeContext.Config.WorkerStackBytes);

            var small = DeepestRecursion(smallContext);
            var large = DeepestRecursion(largeContext);

            Assert.True(large > small * 4, $"small {small}, large {large}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_non_positive_stack_size_is_a_programmer_error(int stackBytes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1, WorkerStackBytes = stackBytes }));
    }

    private static int DeepestRecursionOnAWorker(int stackBytes, int ceiling)
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1, WorkerStackBytes = stackBytes });

        return DeepestRecursion(context, ceiling);
    }

    private static int DeepestRecursion(ConcurrencyContext context, int ceiling = int.MaxValue)
    {
        var depth = 0;

        var result = context.Run(() =>
        {
            try
            {
                Recurse(ceiling);
            }
            catch (InsufficientExecutionStackException)
            {
            }
        });

        Assert.True(result.IsCompleted);

        return depth;

        void Recurse(int limit)
        {
            Span<byte> frame = stackalloc byte[FrameBytes];
            frame[0] = 1;
            depth++;

            if (depth >= limit)
            {
                return;
            }

            RuntimeHelpers.EnsureSufficientExecutionStack();
            Recurse(limit);
        }
    }
}
