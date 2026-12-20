namespace AAALogistics.Domain.Handling;

public enum StorageJoin
{
    Allow,
    Forbid,
    Restricted,
}

public static class StorageCompatibility
{
    private static readonly string[] Columns =
    [
        "1", "2A", "2B", "3", "4.1A", "4.1B", "4.2", "4.3", "5.1A", "5.1B", "5.1C", "5.2",
        "6.1A", "6.1B", "6.1C", "6.1D", "6.2", "7", "8A", "8B", "10-13", "10", "11", "12", "13",
    ];

    // Tabla 12 TRGS 510 (16.02.2021). + juntos, - separado, número = condición.
    private static readonly Dictionary<string, string> Rows = new(StringComparer.OrdinalIgnoreCase)
    {
        ["1"] = "1------------------------",
        ["2A"] = "-32-------1-------2+2-2++",
        ["2B"] = "-2++------1-++++--+++++++",
        ["3"] = "--++-----4--+-+6--++5+5++",
        ["4.1A"] = "----11-----1------1111111",
        ["4.1B"] = "----1+66-4-18-+6--+++++++",
        ["4.2"] = "-----6+6------66--66666++",
        ["4.3"] = "-----66+------66--666666+",
        ["5.1A"] = "--------++-------------++",
        ["5.1B"] = "---4-4--++1-4466--7+777++",
        ["5.1C"] = "-11------11-------1111111",
        ["5.2"] = "----11-----+--------111++",
        ["6.1A"] = "--++-8---4--++++--++5+5++",
        ["6.1B"] = "--+------4--++++--++5+5++",
        ["6.1C"] = "--++-+66-6--++++--+++++++",
        ["6.1D"] = "--+6-666-6--++++--+++++++",
        ["6.2"] = "----------------+--------",
        ["7"] = "-----------------1-------",
        ["8A"] = "-2++1+66-71-++++--+++++++",
        ["8B"] = "-+++1+66-+1-++++--+++++++",
        ["10"] = "--++1+66-711++++--+++++++",
        ["11"] = "-2+51+66-71155++--+++++++",
        ["12"] = "-+++1++6++1+++++--+++++++",
        ["13"] = "-+++1+++++1+++++--+++++++",
    };

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim().ToUpperInvariant();
        if (!Rows.ContainsKey(text))
        {
            throw new ArgumentException("La clase de almacenamiento no está en TRGS 510.");
        }

        return text;
    }

    public static (StorageJoin Join, int? Condition) Decide(string left, string right)
    {
        var a = Normalize(left) ?? throw new ArgumentException("Clase vacía.");
        var b = Normalize(right) ?? throw new ArgumentException("Clase vacía.");
        var row = Rows[a];
        var column = Array.IndexOf(Columns, b);
        if (column < 0 || column >= row.Length)
        {
            return (StorageJoin.Forbid, null);
        }

        var cell = row[column];
        if (cell == '+')
        {
            return (StorageJoin.Allow, null);
        }

        if (cell == '-')
        {
            return (StorageJoin.Forbid, null);
        }

        return (StorageJoin.Restricted, cell - '0');
    }
}
