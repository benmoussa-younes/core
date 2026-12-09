// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Core.UI.Chrome;

internal class ResizeGrips : Grid
{
    private const double Grip = 5;

    public ResizeGrips()
    {
        ColumnDefinitions = new ColumnDefinitions($"{Grip},*,{Grip}");
        RowDefinitions = new RowDefinitions($"{Grip},*,{Grip}");

        Add(WindowEdge.NorthWest, 0, 0, StandardCursorType.TopLeftCorner);
        Add(WindowEdge.North, 0, 1, StandardCursorType.TopSide);
        Add(WindowEdge.NorthEast, 0, 2, StandardCursorType.TopRightCorner);
        Add(WindowEdge.West, 1, 0, StandardCursorType.LeftSide);
        Add(WindowEdge.East, 1, 2, StandardCursorType.RightSide);
        Add(WindowEdge.SouthWest, 2, 0, StandardCursorType.BottomLeftCorner);
        Add(WindowEdge.South, 2, 1, StandardCursorType.BottomSide);
        Add(WindowEdge.SouthEast, 2, 2, StandardCursorType.BottomRightCorner);
    }

    private void Add(WindowEdge edge, int row, int column, StandardCursorType cursor)
    {
        var grip = new Border
        {
            Background = Brushes.Transparent,
            Cursor = new Cursor(cursor),
        };

        grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (TopLevel.GetTopLevel(this) is Window window)
            {
                window.BeginResizeDrag(edge, e);
                e.Handled = true;
            }
        };

        SetRow(grip, row);
        SetColumn(grip, column);
        Children.Add(grip);
    }
}
