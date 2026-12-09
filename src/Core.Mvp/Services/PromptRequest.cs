// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public sealed record PromptRequest(
    string Title,
    string Label,
    string Value = "",
    string ConfirmLabel = "OK",
    string CancelLabel = "Cancel",
    bool IsPassword = false)
{
    public override string ToString() =>
        $"PromptRequest {{ Title = {Title}, Label = {Label}, Value = {(IsPassword ? "[redacted]" : Value)}, " +
        $"ConfirmLabel = {ConfirmLabel}, CancelLabel = {CancelLabel}, IsPassword = {IsPassword} }}";
}
