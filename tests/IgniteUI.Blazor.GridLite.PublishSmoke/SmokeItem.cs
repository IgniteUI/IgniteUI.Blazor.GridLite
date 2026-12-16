using System.Text.Json.Serialization;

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

// On WebAssembly this type's Data goes as columns, not JSON: typed columns, a list of objects (a child table) and a
// dictionary (its JSON text).
public class SmokeRow
{
    public string Name { get; set; } = "";

    public double Price { get; set; }

    public int? Stock { get; set; }

    public bool Active { get; set; }

    public DateTime Added { get; set; }

    public SmokeLevel Level { get; set; }

    public List<string>? Tags { get; set; }

    public List<SmokeSkill?>? Skills { get; set; }

    public Dictionary<string, int>? Counts { get; set; }
}

public class SmokeSkill
{
    public string Name { get; set; } = "";

    public int Level { get; set; }
}

// A converter on a property changes how the item is written, so this type's Data goes as JSON.
public class SmokeKeyed
{
    public string Name { get; set; } = "";

    public Guid Key { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<SmokeLevel>))]
    public SmokeLevel Level { get; set; }
}

public enum SmokeLevel
{
    Low,
    High = 5,
}
