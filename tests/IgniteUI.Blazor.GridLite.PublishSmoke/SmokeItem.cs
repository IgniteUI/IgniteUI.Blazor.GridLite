namespace IgniteUI.Blazor.GridLite.PublishSmoke;

// Top-level and without trim attributes on purpose: types nested in a component class are kept with it,
// which would hide exactly the trimming the smoke checks look for.
public class SmokeItem
{
    public string Name { get; set; } = "";

    public double Price { get; set; }

    public SmokeDetail Detail { get; set; } = new();
}

public class SmokeDetail
{
    public string Code { get; set; } = "";
}

// Only columnar-supported properties: on WebAssembly this type's Data goes as columns, not JSON.
public class SmokeRow
{
    public string Name { get; set; } = "";

    public double Price { get; set; }

    public int? Stock { get; set; }

    public bool Active { get; set; }

    public DateTime Added { get; set; }

    public SmokeLevel Level { get; set; }
}

// A Guid has no column kind, so this type's Data goes as JSON.
public class SmokeKeyed
{
    public string Name { get; set; } = "";

    public Guid Key { get; set; }
}

public enum SmokeLevel
{
    Low,
    High = 5,
}
