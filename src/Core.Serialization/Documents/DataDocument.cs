// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Tables;

namespace Core.Serialization.Documents;

public sealed class DataDocument
{
    public DataDocument(DataTable root, IReadOnlyList<DataTable>? sections = null)
    {
        ArgumentNullException.ThrowIfNull(root);

        Root = root;
        Sections = sections is null ? [] : [.. sections];

        if (Sections.Count > 1)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);

            foreach (var section in Sections)
            {
                if (!names.Add(section.Name))
                {
                    throw new ArgumentException($"A section named '{section.Name}' appears more than once.", nameof(sections));
                }
            }
        }
    }

    public DataTable Root { get; }

    public IReadOnlyList<DataTable> Sections { get; }

    public bool TryGetSection(string name, out DataTable? section)
    {
        ArgumentNullException.ThrowIfNull(name);

        foreach (var candidate in Sections)
        {
            if (string.Equals(candidate.Name, name, StringComparison.Ordinal))
            {
                section = candidate;
                return true;
            }
        }

        section = null;
        return false;
    }

    public static DataDocument FromTable(DataTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        return new DataDocument(table);
    }
}
