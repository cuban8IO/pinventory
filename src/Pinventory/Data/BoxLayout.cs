namespace Pinventory.Data;

/// <summary>Ein Fach im Raster einer Box: Nummer, Lage (ab 0, oben links) und Größe in Rasterzellen.</summary>
public record Compartment(int Number, int Row, int Column, int RowSpan, int ColumnSpan);

/// <summary>
/// Fach-Aufteilung einer Box als Raster. Jede Zelle trägt die Nummer ihres Fachs; ein Fach über mehrere Zellen ist immer ein
/// Rechteck. Die Fächer sind zeilenweise von oben links nummeriert (1, 2, 3 …). Als Text: Zeilen durch "/", Zellen durch ","
/// getrennt – "1,1,2/3,4,5" ist eine Box mit zwei Zeilen, oben ein doppelt breites Fach.
/// </summary>
public sealed class BoxLayout
{
    public const int MaxSize = 20;

    private readonly int[,] cells;

    private BoxLayout(int[,] cells) => this.cells = Renumber(cells);

    public int Rows => cells.GetLength(0);
    public int Columns => cells.GetLength(1);

    /// <summary>Nummer des Fachs in einer Zelle.</summary>
    public int this[int row, int column] => cells[row, column];

    /// <summary>Anzahl der Fächer.</summary>
    public int Count => Compartments.Count;

    /// <summary>Raster mit lauter einzelnen Fächern.</summary>
    public static BoxLayout Grid(int rows, int columns)
    {
        rows = Math.Clamp(rows, 1, MaxSize);
        columns = Math.Clamp(columns, 1, MaxSize);
        var cells = new int[rows, columns];
        for (var r = 0; r < rows; r++)
            for (var c = 0; c < columns; c++)
                cells[r, c] = r * columns + c + 1;
        return new BoxLayout(cells);
    }

    /// <summary>Liest ein Raster aus Text. Ungültiges ergibt ein einzelnes Fach; Fächer, die kein Rechteck sind, werden aufgeteilt.</summary>
    public static BoxLayout Parse(string? text)
    {
        var rows = (text ?? "").Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(r => r.Split(',', StringSplitOptions.TrimEntries)).ToList();
        if (rows.Count is 0 or > MaxSize || rows.Any(r => r.Length != rows[0].Length) || rows[0].Length > MaxSize
            || rows.SelectMany(r => r).Any(s => !int.TryParse(s, out var n) || n < 1))
            return Grid(1, 1);

        var cells = new int[rows.Count, rows[0].Length];
        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < rows[0].Length; c++)
                cells[r, c] = int.Parse(rows[r][c]);

        // Fächer, die kein volles Rechteck bilden, in einzelne Zellen aufteilen.
        var next = cells.Cast<int>().Max() + 1;
        foreach (var number in cells.Cast<int>().Distinct().ToList())
        {
            var (r0, c0, r1, c1) = Bounds(cells, number);
            var inside = Enumerable.Range(r0, r1 - r0 + 1).SelectMany(r => Enumerable.Range(c0, c1 - c0 + 1).Select(c => cells[r, c]));
            if (inside.All(n => n == number)) continue;
            for (var r = 0; r < cells.GetLength(0); r++)
                for (var c = 0; c < cells.GetLength(1); c++)
                    if (cells[r, c] == number) cells[r, c] = next++;
        }
        return new BoxLayout(cells);
    }

    public override string ToString() =>
        string.Join("/", Enumerable.Range(0, Rows).Select(r => string.Join(",", Enumerable.Range(0, Columns).Select(c => cells[r, c]))));

    /// <summary>Die Fächer in Nummernfolge.</summary>
    public IReadOnlyList<Compartment> Compartments =>
        cells.Cast<int>().Distinct().Order().Select(n =>
        {
            var (r0, c0, r1, c1) = Bounds(cells, n);
            return new Compartment(n, r0, c0, r1 - r0 + 1, c1 - c0 + 1);
        }).ToList();

    /// <summary>Ändert die Rastergröße. Zusammengefasste Fächer bleiben, soweit sie noch hineinpassen; neue Zellen sind einzelne Fächer.</summary>
    public BoxLayout Resize(int rows, int columns)
    {
        rows = Math.Clamp(rows, 1, MaxSize);
        columns = Math.Clamp(columns, 1, MaxSize);
        var result = new int[rows, columns];
        var next = Count + 1;
        for (var r = 0; r < rows; r++)
            for (var c = 0; c < columns; c++)
                result[r, c] = r < Rows && c < Columns ? cells[r, c] : next++;
        return new BoxLayout(result);
    }

    /// <summary>
    /// Fasst Fächer zu einem zusammen – zu dem Rechteck, das sie umschließt. Null, wenn das Rechteck ein anderes Fach nur
    /// teilweise enthält oder nur ein Fach betroffen ist.
    /// </summary>
    public BoxLayout? Merge(IEnumerable<int> numbers)
    {
        var selected = numbers.Distinct().Where(n => n >= 1 && n <= Count).ToList();
        if (selected.Count < 2) return null;

        var bounds = selected.Select(n => Bounds(cells, n)).ToList();
        var (r0, c0, r1, c1) = (bounds.Min(b => b.R0), bounds.Min(b => b.C0), bounds.Max(b => b.R1), bounds.Max(b => b.C1));
        for (var r = r0; r <= r1; r++)
            for (var c = c0; c <= c1; c++)
            {
                var (br0, bc0, br1, bc1) = Bounds(cells, cells[r, c]);
                if (br0 < r0 || bc0 < c0 || br1 > r1 || bc1 > c1) return null;
            }

        var result = (int[,])cells.Clone();
        for (var r = r0; r <= r1; r++)
            for (var c = c0; c <= c1; c++)
                result[r, c] = selected[0];
        return new BoxLayout(result);
    }

    /// <summary>Teilt ein Fach wieder in einzelne Zellen auf.</summary>
    public BoxLayout Split(int number)
    {
        var result = (int[,])cells.Clone();
        var next = Count + 1;
        var first = true;
        for (var r = 0; r < Rows; r++)
            for (var c = 0; c < Columns; c++)
            {
                if (result[r, c] != number) continue;
                if (!first) result[r, c] = next++;
                first = false;
            }
        return new BoxLayout(result);
    }

    /// <summary>Kurzbeschreibung, z.B. "4 × 6 · 22 Fächer".</summary>
    public string Summary => Count == Rows * Columns
        ? L("{0} × {1} · {2} Fächer", Rows, Columns, Count)
        : L("{0} × {1} · {2} Fächer (teils zusammengefasst)", Rows, Columns, Count);

    private static (int R0, int C0, int R1, int C1) Bounds(int[,] cells, int number)
    {
        int r0 = int.MaxValue, c0 = int.MaxValue, r1 = -1, c1 = -1;
        for (var r = 0; r < cells.GetLength(0); r++)
            for (var c = 0; c < cells.GetLength(1); c++)
            {
                if (cells[r, c] != number) continue;
                r0 = Math.Min(r0, r); c0 = Math.Min(c0, c);
                r1 = Math.Max(r1, r); c1 = Math.Max(c1, c);
            }
        return (r0, c0, r1, c1);
    }

    /// <summary>Nummeriert die Fächer zeilenweise von oben links neu durch.</summary>
    private static int[,] Renumber(int[,] cells)
    {
        var map = new Dictionary<int, int>();
        var result = new int[cells.GetLength(0), cells.GetLength(1)];
        for (var r = 0; r < cells.GetLength(0); r++)
            for (var c = 0; c < cells.GetLength(1); c++)
            {
                if (!map.TryGetValue(cells[r, c], out var n)) map[cells[r, c]] = n = map.Count + 1;
                result[r, c] = n;
            }
        return result;
    }
}
