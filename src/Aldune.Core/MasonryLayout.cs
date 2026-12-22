namespace Aldune.Core;

/// <summary>The cards of the Masonry dock design: how tall each one is and where it goes.</summary>
public static class MasonryLayout
{
    /// <summary>Three heights by the number of lines under the title (blank ones do not count): none, one or two, three or more.</summary>
    public static double CardHeight(string? text)
    {
        int lines = (text ?? "").Split('\n').Count(l => !string.IsNullOrWhiteSpace(l)) - 1;
        return lines <= 0 ? 56 : lines <= 2 ? 76 : 100;
    }

    /// <summary>Each card, in order, goes to the column that ends highest; a tie goes to the left one.</summary>
    public static IReadOnlyList<(int Column, double Top)> Place(IReadOnlyList<double> heights, int columns, double gap)
    {
        var ends = new double[columns];
        var places = new List<(int, double)>(heights.Count);
        foreach (var height in heights)
        {
            int column = 0;
            for (int i = 1; i < columns; i++)
                if (ends[i] < ends[column]) column = i;
            places.Add((column, ends[column]));
            ends[column] += height + gap;
        }
        return places;
    }
}
