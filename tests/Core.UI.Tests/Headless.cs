// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Core.UI.Hosting;

[assembly: AvaloniaTestApplication(typeof(Core.UI.Tests.TestAppBuilder))]

namespace Core.UI.Tests;

[CollectionDefinition("headless", DisableParallelization = true)]
public sealed class HeadlessCollection
{
}

public sealed class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<HeadlessApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .UseSkia();
    }
}

internal sealed partial class HeadlessApp : CoreApplication
{
    protected override string ApplicationId => "core-headless";

    public override void Initialize()
    {
        base.Initialize();
        AvaloniaXamlLoader.Load(this);
    }
}

internal static class Headless
{
    private static readonly HeadlessUnitTestSession Session =
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(Headless).Assembly);

    public static Task Dispatch(Action action)
    {
        return Session.Dispatch(action, CancellationToken.None);
    }

    public static Task<T> Dispatch<T>(Func<T> func)
    {
        return Session.Dispatch(func, CancellationToken.None);
    }

    public static async Task Dispatch(Func<Task> action)
    {
        await Session.Dispatch(
            async () =>
            {
                await action().ConfigureAwait(true);
                return true;
            },
            CancellationToken.None);
    }
}
