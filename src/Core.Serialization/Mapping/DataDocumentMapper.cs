// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Core.Results;
using Core.Serialization.Codecs.Json;
using Core.Serialization.Documents;

namespace Core.Serialization.Mapping;

public static class DataDocumentMapper
{
    public static Result<DataDocument> ToDocument<T>(T value, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, typeInfo);

        return JsonDataReader.Read(bytes);
    }

    public static Result<T> FromDocument<T>(DataDocument document, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(typeInfo);

        var encoded = JsonDataWriter.WriteToUtf8Bytes(document);

        if (encoded.IsFailure)
        {
            return Result<T>.Failure(encoded.Error);
        }

        try
        {
            return Result<T>.Success(JsonSerializer.Deserialize(encoded.Value, typeInfo)!);
        }
        catch (JsonException exception)
        {
            return Result<T>.Failure(
                new CoreError(
                    "serialization.invalid_document",
                    $"The document does not map to {typeInfo.Type.Name}: {exception.Message}"));
        }
    }
}
