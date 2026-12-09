// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.IntegrationTests;

internal static class GuiTests
{
    public const string Variable = "CORE_GUI_TESTS";

    public static bool IsEnabled =>
        string.Equals(Environment.GetEnvironmentVariable(Variable), "1", StringComparison.Ordinal);
}

public sealed class GuiFactAttribute : FactAttribute
{
    public GuiFactAttribute(
        [System.Runtime.CompilerServices.CallerFilePath] string sourceFilePath = "",
        [System.Runtime.CompilerServices.CallerLineNumber] int sourceLineNumber = 0)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (!GuiTests.IsEnabled)
        {
            Skip = string.Concat("Set ", GuiTests.Variable, "=1 and run under a display (Xvfb is enough).");
        }
    }
}
