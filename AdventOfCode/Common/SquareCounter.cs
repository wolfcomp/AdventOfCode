using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace AdventOfCode.Common;

/// <summary>
/// Counts the squares in a character grid that have the corner character at all four corners.
/// </summary>
public static class SquareCounter
{
    private const int ColumnsPerVector = 256;

    /// <param name="grid">Rows of the grid, one row on each line. The rows can have different lengths, and a missing cell is empty.</param>
    /// <param name="tilted">If true, also count the squares whose sides are not parallel to the grid.</param>
    public static long Count(ReadOnlySpan<char> grid, char corner = '#', bool tilted = false)
    {
        var height = 0;
        var width = 0;
        foreach (var line in grid.EnumerateLines())
        {
            height++;
            width = Math.Max(width, line.Length);
        }

        var stride = (width + ColumnsPerVector - 1) / ColumnsPerVector;
        var table = BuildShiftTable(grid, corner, height, width, stride);
        return CountCorners(table, height, width, stride, tilted);
    }

    // The hot loop reads each row at many column shifts. If the table holds every shift, the loop does no shifts across word edges.
    // Shift s of row r starts at vector (r * width + s) * stride. Bit c of shift s is column c + s.
    private static Vector256<ulong>[] BuildShiftTable(ReadOnlySpan<char> grid, char corner, int height, int width, int stride)
    {
        // The shift loop writes all words of each shift after shift 0, thus only shift 0 must start at zero.
        var table = GC.AllocateUninitializedArray<Vector256<ulong>>(height * width * stride);
        var words = MemoryMarshal.Cast<Vector256<ulong>, ulong>(table.AsSpan());
        var wordsPerShift = stride * Vector256<ulong>.Count;
        var r = 0;
        foreach (var line in grid.EnumerateLines())
        {
            var row = words.Slice(r * width * wordsPerShift, width * wordsPerShift);
            row[..wordsPerShift].Clear();
            for (var c = 0; c < line.Length; c++)
            {
                if (line[c] == corner)
                {
                    row[c >> 6] |= 1UL << (c & 63);
                }
            }

            for (var s = 1; s < width; s++)
            {
                var previous = row.Slice((s - 1) * wordsPerShift, wordsPerShift);
                var next = row.Slice(s * wordsPerShift, wordsPerShift);
                for (var i = 0; i < wordsPerShift - 1; i++)
                {
                    next[i] = (previous[i] >> 1) | (previous[i + 1] << 63);
                }
                next[^1] = previous[^1] >> 1;
            }
            r++;
        }
        return table;
    }

    // Of the four side vectors of a square, exactly one is (a, b) with a >= 1 and b >= 0. Thus each square is found once.
    // The corners are in rows top, top + a, top + b and top + a + b, at columns c + a, c + a + b, c and c + b.
    // The pointers move past the end of the table after the last step, thus they cannot be managed refs.
    private static unsafe long CountCorners(Vector256<ulong>[] table, int height, int width, int stride, bool tilted)
    {
        var rowSize = width * stride;
        long squares = 0;
        fixed (Vector256<ulong>* origin = table)
        {
            for (var top = 0; top < height; top++)
            {
                for (var a = 1; top + a < height && a < width; a++)
                {
                    var maxB = tilted ? Math.Min(height - 1 - top - a, width - 1 - a) : 0;
                    for (var k = 0; k < stride; k++)
                    {
                        var upper = origin[(top * width + a) * stride + k];
                        if (upper == Vector256<ulong>.Zero)
                        {
                            continue;
                        }

                        var left = origin + top * rowSize + k;
                        var right = origin + ((top + a) * width + a) * stride + k;
                        var bottom = origin + (top + a) * rowSize + k;
                        for (var b = 0; b <= maxB; b++)
                        {
                            var corners = upper & *left & *right & *bottom;
                            // Few candidates are squares, thus the popcount is almost never necessary.
                            if (corners != Vector256<ulong>.Zero)
                            {
                                squares += PopCount(corners);
                            }
                            left += rowSize;
                            right += stride;
                            bottom += rowSize + stride;
                        }
                    }
                }
            }
        }
        return squares;
    }

    private static int PopCount(Vector256<ulong> v) =>
        BitOperations.PopCount(v.GetElement(0)) + BitOperations.PopCount(v.GetElement(1))
        + BitOperations.PopCount(v.GetElement(2)) + BitOperations.PopCount(v.GetElement(3));
}
