// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Results;
using Core.Serialization.Documents;
using Core.Serialization.Tables;
using Core.Serialization.Values;

namespace Core.Serialization.Codecs.Json;

public static class JsonDataWriter
{
    public static Result<bool> Write(DataDocument document, IBufferWriter<byte> writer) =>
        Write(document, writer, JsonNumberFormat.Default);

    public static Result<bool> Write(DataDocument document, IBufferWriter<byte> writer, JsonNumberFormat numberFormat) =>
        Write(document, writer, numberFormat, JsonEscaping.Default);

    public static Result<bool> Write(DataDocument document, IBufferWriter<byte> writer, JsonNumberFormat numberFormat, JavaScriptEncoder escaping)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(escaping);

        if (document.Sections.Count > 0 && document.Root.RowCount > 1)
        {
            return Result<bool>.Failure(
                new CoreError(
                    CoreErrorCodes.SerializationInvalidDocument,
                    "A JSON document with sections must have at most one root row."));
        }

        return Run(writer, escaping, json => WriteDocument(json, document, numberFormat), "document");
    }

    public static Result<byte[]> WriteToUtf8Bytes(DataDocument document) =>
        WriteToUtf8Bytes(document, JsonNumberFormat.Default);

    public static Result<byte[]> WriteToUtf8Bytes(DataDocument document, JsonNumberFormat numberFormat) =>
        WriteToUtf8Bytes(document, numberFormat, JsonEscaping.Default);

    public static Result<byte[]> WriteToUtf8Bytes(DataDocument document, JsonNumberFormat numberFormat, JavaScriptEncoder escaping)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(escaping);

        return Utf8Buffer.ToUtf8Bytes((document, numberFormat, escaping), static (state, buffer) =>
            Write(state.document, buffer, state.numberFormat, state.escaping));
    }

    public static Result<bool> WriteNode(DataNode node, IBufferWriter<byte> writer) =>
        WriteNode(node, writer, JsonNumberFormat.Default);

    public static Result<bool> WriteNode(DataNode node, IBufferWriter<byte> writer, JsonNumberFormat numberFormat) =>
        WriteNode(node, writer, numberFormat, JsonEscaping.Default);

    public static Result<bool> WriteNode(DataNode node, IBufferWriter<byte> writer, JsonNumberFormat numberFormat, JavaScriptEncoder escaping)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(escaping);

        return Run(writer, escaping, json => WriteNodeValue(json, node, numberFormat), "node");
    }

    public static Result<byte[]> WriteNodeToUtf8Bytes(DataNode node) =>
        WriteNodeToUtf8Bytes(node, JsonNumberFormat.Default);

    public static Result<byte[]> WriteNodeToUtf8Bytes(DataNode node, JsonNumberFormat numberFormat) =>
        WriteNodeToUtf8Bytes(node, numberFormat, JsonEscaping.Default);

    public static Result<byte[]> WriteNodeToUtf8Bytes(DataNode node, JsonNumberFormat numberFormat, JavaScriptEncoder escaping)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(escaping);

        return Utf8Buffer.ToUtf8Bytes((node, numberFormat, escaping), static (state, buffer) =>
            WriteNode(state.node, buffer, state.numberFormat, state.escaping));
    }

    private static Result<bool> Run(IBufferWriter<byte> writer, JavaScriptEncoder escaping, Action<Utf8JsonWriter> write, string subject)
    {
        try
        {
            using (var json = new Utf8JsonWriter(writer, new JsonWriterOptions { SkipValidation = true, Encoder = escaping }))
            {
                write(json);
                json.Flush();
            }
        }
        catch (ArgumentException exception)
        {
            return Result<bool>.Failure(
                new CoreError(CoreErrorCodes.SerializationInvalidDocument, $"The {subject} has a value JSON cannot write: {exception.Message}"));
        }
        catch (InvalidOperationException exception)
        {
            return Result<bool>.Failure(
                new CoreError(CoreErrorCodes.SerializationDepthExceeded, $"The {subject} nests deeper than JSON allows: {exception.Message}"));
        }

        return Result<bool>.Success(true);
    }

    private static void WriteDocument(Utf8JsonWriter json, DataDocument document, JsonNumberFormat numberFormat)
    {
        if (document.Sections.Count == 0)
        {
            if (document.Root.ColumnCount == 0)
            {
                json.WriteStartObject();
                json.WriteEndObject();
                return;
            }

            if (document.Root.RowCount == 1)
            {
                WriteRowObject(json, document.Root, 0, numberFormat);
            }
            else
            {
                WriteTableArray(json, document.Root, numberFormat);
            }

            return;
        }

        json.WriteStartObject();

        if (document.Root.RowCount == 1)
        {
            WriteRowProperties(json, document.Root, 0, numberFormat);
        }

        foreach (var section in document.Sections)
        {
            json.WritePropertyName(section.Name);
            WriteTableArray(json, section, numberFormat);
        }

        json.WriteEndObject();
    }

    private static void WriteTableArray(Utf8JsonWriter json, DataTable table, JsonNumberFormat numberFormat)
    {
        json.WriteStartArray();

        for (var row = 0; row < table.RowCount; row++)
        {
            WriteRowObject(json, table, row, numberFormat);
        }

        json.WriteEndArray();
    }

    private static void WriteRowObject(Utf8JsonWriter json, DataTable table, int row, JsonNumberFormat numberFormat)
    {
        json.WriteStartObject();
        WriteRowProperties(json, table, row, numberFormat);
        json.WriteEndObject();
    }

    private static void WriteRowProperties(Utf8JsonWriter json, DataTable table, int row, JsonNumberFormat numberFormat)
    {
        for (var column = 0; column < table.ColumnCount; column++)
        {
            json.WritePropertyName(table.Schema[column].Name);
            WriteCell(json, table[row, column], numberFormat);
        }
    }

    private static void WriteCell(Utf8JsonWriter json, DataValue value, JsonNumberFormat numberFormat)
    {
        switch (value.Kind)
        {
            case DataKind.Null:
                json.WriteNullValue();
                break;
            case DataKind.Boolean:
                value.TryGetBoolean(out var boolean);
                json.WriteBooleanValue(boolean);
                break;
            case DataKind.Integer:
                value.TryGetInteger(out var integer);
                json.WriteNumberValue(integer);
                break;
            case DataKind.Number:
                value.TryGetNumber(out var number);

                var rendered = numberFormat.Render(number);
                if (rendered is null)
                {
                    json.WriteNumberValue(number);
                }
                else
                {
                    try
                    {
                        json.WriteRawValue(rendered, skipInputValidation: false);
                    }
                    catch (Exception exception) when (exception is JsonException or ArgumentException)
                    {
                        throw new ArgumentException(
                            $"The number format produced '{rendered}', which is not a JSON number.", exception);
                    }
                }

                break;
            case DataKind.Decimal:
                value.TryGetDecimal(out var decimalValue);
                json.WriteNumberValue(decimalValue);
                break;
            case DataKind.Text:
                value.TryGetText(out var text);
                json.WriteStringValue(text);
                break;
            case DataKind.Date:
                value.TryGetDate(out var date);
                json.WriteStringValue(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                break;
            case DataKind.Time:
                value.TryGetTime(out var time);
                json.WriteStringValue(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
                break;
            case DataKind.Timestamp:
                value.TryGetTimestamp(out var timestamp);
                json.WriteStringValue(timestamp.ToString("O", CultureInfo.InvariantCulture));
                break;
            case DataKind.Node:
                value.TryGetNode(out var node);
                WriteNodeValue(json, node!, numberFormat);
                break;
        }
    }

    private static void WriteNodeValue(Utf8JsonWriter json, DataNode node, JsonNumberFormat numberFormat)
    {
        switch (node.Kind)
        {
            case DataNodeKind.Scalar:
                WriteCell(json, node.Value, numberFormat);
                break;
            case DataNodeKind.List:
                json.WriteStartArray();

                foreach (var item in node.Items)
                {
                    WriteNodeValue(json, item, numberFormat);
                }

                json.WriteEndArray();
                break;
            case DataNodeKind.Map:
                json.WriteStartObject();

                foreach (var property in node.Properties)
                {
                    json.WritePropertyName(property.Name);
                    WriteNodeValue(json, property.Value, numberFormat);
                }

                json.WriteEndObject();
                break;
        }
    }
}
