using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IgniteUI.Blazor.Controls.Internal;

namespace IgniteUI.Blazor.GridLite.Tests;

/// <summary>
/// The columnar handoff must give the client the same rows as the JSON path. Each batch is decoded as
/// igc-grid-lite-entry.js does and compared with <c>JSON.parse</c> of <see cref="AppValueSerializer"/>'s output
/// (doubles bit for bit). Also pins down when a type or data set falls back to JSON.
/// </summary>
public class ColumnarSchemaTests
{
    public enum Level { Low, High = 5 }

    public enum Wide : ulong { Zero, Max = ulong.MaxValue }

    public enum Signed : sbyte { Minus = -3, Zero = 0 }

    [Flags]
    public enum Access : byte { None = 0, Read = 1, Write = 2 }

    public sealed class AllKinds
    {
        public string? Text { get; set; }
        public int Int { get; set; }
        public long Long { get; set; }
        public short Short { get; set; }
        public byte Byte { get; set; }
        public sbyte SByte { get; set; }
        public ushort UShort { get; set; }
        public uint UInt { get; set; }
        public ulong ULong { get; set; }
        public double Double { get; set; }
        public float Float { get; set; }
        public decimal Decimal { get; set; }
        public bool Bool { get; set; }
        public DateTime DateTime { get; set; }
        public DateTimeOffset DateTimeOffset { get; set; }
        public DateOnly DateOnly { get; set; }
        public Guid Guid { get; set; }
        public Level Level { get; set; }
        public Wide Wide { get; set; }
        public Signed Signed { get; set; }
        public Access Access { get; set; }
        public int? NInt { get; set; }
        public long? NLong { get; set; }
        public double? NDouble { get; set; }
        public float? NFloat { get; set; }
        public decimal? NDecimal { get; set; }
        public bool? NBool { get; set; }
        public DateTime? NDateTime { get; set; }
        public DateTimeOffset? NDateTimeOffset { get; set; }
        public DateOnly? NDateOnly { get; set; }
        public Guid? NGuid { get; set; }
        public Level? NLevel { get; set; }
    }

    public sealed class Texts
    {
        public string? A { get; set; }
        public string? B { get; set; }
    }

    public sealed class Conditions
    {
        [JsonIgnore]
        public string Ignored { get; set; } = "hidden";

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string? NeverString { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public int? NeverInt { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public Level? NeverLevel { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? NullString { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int DefaultInt { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public double DefaultDouble { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public long DefaultLong { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DefaultBool { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public DateTime DefaultDate { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string? DefaultString { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int? DefaultNullableInt { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public Level DefaultLevel { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public Level? DefaultNullableLevel { get; set; }
    }

    public class Shape
    {
        public int Id { get; set; }

        [JsonPropertyName("display name")]
        public string? Name { get; set; }

        [JsonPropertyOrder(-1)]
        public string First { get; set; } = "first";

        [JsonInclude]
        public int PrivateGetter { private get; set; }

        public int NoGetter { set { } }

        public int Hidden { private get; set; }

        public static int Static { get; set; } = 1;

        public int this[int index] => index;

        public virtual string Virtual => "base";
    }

    public sealed class DerivedShape : Shape
    {
        public string Extra { get; set; } = "not written: the list is of Shape";

        public override string Virtual => "derived";
    }

    public interface IItem
    {
        int Id { get; }

        string Name { get; }
    }

    public sealed class Item : IItem
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";

        public string NotOnTheInterface { get; set; } = "x";
    }

    public sealed class Address
    {
        public string? City { get; set; }

        [JsonPropertyName("zip")]
        public int? Zip { get; set; }

        public Geo? Geo { get; set; }
    }

    public sealed class Geo { public double Lat { get; set; } public double Lng { get; set; } }

    public record Contact(string Name, Level Level);

    public sealed class Group
    {
        public string? Name { get; set; }
        public List<string>? Lines { get; set; }
    }

    public sealed class WithCollections
    {
        public int Id { get; set; }
        public List<int>? Numbers { get; set; }
        public string[]? Tags { get; set; }
        public List<Address?>? Addresses { get; set; }
        public IEnumerable<Level>? Levels { get; set; }
        public List<int?>? Maybe { get; set; }
        public List<DateTime>? Dates { get; set; }
        public List<Guid>? Ids { get; set; }
        public List<List<int>?>? Grid { get; set; }
        public List<Group>? Groups { get; set; }
        public List<double>? Weights { get; set; }
        public Dictionary<string, double>? Scores { get; set; }
        public List<object?>? Mixed { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public List<string>? NeverList { get; set; }

        public Group? Lead { get; set; }
    }

    public sealed class Tree
    {
        public string Name { get; set; } = "";
        public List<Tree> Children { get; set; } = [];
    }

    // A positional record with computed properties, as in the Grid Lite samples.
    public record Member(int Id, string FirstName, string LastName, DateOnly Registered, bool Active)
    {
        public string Name => $"{FirstName} {LastName}";

        public string RegisteredLabel => Registered.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    public sealed class Order
    {
        public int Id { get; set; }
        public Address? Billing { get; set; }
        public string? Note { get; set; }
        public Address? Shipping { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public Contact? Contact { get; set; }

        public DateTime Placed { get; set; }
    }

    // Values without a column kind of their own: each is its JSON text.
    public struct Point { public int X { get; set; } }

    public sealed class Node { public int Id { get; set; } public Node? Next { get; set; } }

    [JsonConverter(typeof(JsonStringEnumConverter<Named>))]
    public enum Named { One, Two }

    [JsonPolymorphic]
    [JsonDerivedType(typeof(PolymorphicDerived), "derived")]
    public class PolymorphicBase { public int Id { get; set; } }

    public sealed class PolymorphicDerived : PolymorphicBase { public int More { get; set; } }

    public sealed class Untyped
    {
        public char Letter { get; set; }
        public TimeSpan Span { get; set; }
        public TimeOnly Time { get; set; }
        public Half Half { get; set; }
        public Int128 Big { get; set; }
        public byte[]? Bytes { get; set; }
        public object? Any { get; set; }
        public Point Point { get; set; }
        public Point? MaybePoint { get; set; }
        public Named Named { get; set; }
        public Dictionary<string, int>? Map { get; set; }

        // Typed until the type repeats, then JSON text.
        public Node? Node { get; set; }

        // Nested types whose contract only the serializer can reproduce.
        public PolymorphicBase? Poly { get; set; }
        public WithExtensionData? Extra { get; set; }
        public WithConverter? Converted { get; set; }
    }

    // Whole-type fallbacks: the item type's own contract changes how it is written.
    public sealed class WithConverter { [JsonConverter(typeof(JsonStringEnumConverter))] public Level Level { get; set; } }
    public sealed class WithNumberHandling { [JsonNumberHandling(JsonNumberHandling.WriteAsString)] public int Value { get; set; } }

    [JsonNumberHandling(JsonNumberHandling.WriteAsString)]
    public sealed class WithTypeNumberHandling { public int Value { get; set; } }

    public sealed class WithExtensionData
    {
        public int Id { get; set; }

        [JsonExtensionData]
        public Dictionary<string, object>? Extra { get; set; }
    }

    public sealed class WithCallback : IJsonOnSerializing
    {
        public int Id { get; set; }

        public void OnSerializing() => Id++;
    }

    public sealed class WithField
    {
        [JsonInclude]
        public int Field;

        public int Prop { get; set; }
    }

    public sealed class WithProtoKey { [JsonPropertyName("__proto__")] public string? Value { get; set; } }

    public sealed class WithSkippedDefaultSpan
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan Span { get; set; }
    }

    public sealed class WithDuplicateNames
    {
        [JsonPropertyName("Same")]
        public int A { get; set; }

        [JsonPropertyName("Same")]
        public int B { get; set; }
    }

    public sealed class WithDouble { public double Value { get; set; } }
    public sealed class WithFloat { public float Value { get; set; } }
    public sealed class WithNullableDouble { public double? Value { get; set; } }

    public sealed class Employee
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Title { get; set; } = "";
        public string Department { get; set; } = "";
        public string Country { get; set; } = "";
        public int Salary { get; set; }
        public double Rating { get; set; }
        public bool Remote { get; set; }
        public string Hired { get; set; } = "";
    }

    [Fact]
    public void AllKinds_MatchJson()
    {
        var local = new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Local);
        AssertParity<AllKinds>(
        [
            new()
            {
                Text = "Ann", Int = 1, Long = 1L << 40, Short = -2, Byte = 3, SByte = -4, UShort = 5, UInt = 6, ULong = 7,
                Double = 1.25, Float = 0.1f, Decimal = 9.99m, Bool = true,
                DateTime = new DateTime(2024, 3, 5, 10, 30, 0), DateTimeOffset = new DateTimeOffset(2024, 3, 5, 10, 30, 0, TimeSpan.FromHours(2)),
                DateOnly = new DateOnly(2024, 3, 5), Guid = new Guid("0F8FAD5B-D9CB-469F-A165-70867728950E"), Level = Level.High, Wide = Wide.Max, Signed = Signed.Minus, Access = Access.Read | Access.Write,
                NInt = 0, NLong = -1, NDouble = -0.0, NFloat = 1.1f, NDecimal = 1.10m, NBool = false,
                NDateTime = local, NDateTimeOffset = DateTimeOffset.MaxValue, NDateOnly = DateOnly.MinValue, NGuid = Guid.Empty, NLevel = Level.Low,
            },
            new(),
            new()
            {
                Text = "", Int = int.MinValue, Long = long.MaxValue, Short = short.MinValue, Byte = byte.MaxValue, SByte = sbyte.MinValue,
                UShort = ushort.MaxValue, UInt = uint.MaxValue, ULong = ulong.MaxValue, Double = double.MaxValue, Float = float.MaxValue,
                Decimal = decimal.MaxValue, DateTime = DateTime.MaxValue, DateTimeOffset = DateTimeOffset.MinValue, DateOnly = DateOnly.MaxValue,
                Level = (Level)77, Wide = Wide.Zero, Signed = Signed.Zero, Access = (Access)255,
                NInt = int.MaxValue, NDouble = double.Epsilon, NFloat = float.Epsilon, NDecimal = decimal.MinValue,
                NDateTime = DateTime.MinValue, NDateTimeOffset = DateTimeOffset.MinValue, NDateOnly = DateOnly.MaxValue, NLevel = (Level)(-1),
            },
        ]);
    }

    [Fact]
    public void Strings_MatchJson_IncludingUnpairedSurrogates()
    {
        AssertParity<Texts>(
        [
            new() { A = "", B = null },
            new() { A = "Müller", B = "Ivanova 😀 名前" },
            new() { A = "quote \" backslash \\ slash / </script>", B = "tab\tnewline\nnul\0bell\u0007" },
            // A byte order mark first in the block must stay text.
            new() { A = "\uFEFFbom", B = "\uFEFF" },
            // Unpaired: at the end, at the start, alone, reversed.
            new() { A = "high at end \uD83D", B = "\uDE00 low at start" },
            new() { A = "\uD800", B = "\uDC00\uD800" },
            // A high surrogate ending one string and a low one starting the next would pair if decoded together.
            new() { A = "a\uD83D", B = null },
            new() { A = "\uDE00b", B = "\uD83D" },
            new() { A = "\uDE00", B = "pair 😀 then lone \uDE00 and \uD83D" },
        ]);
    }

    [Fact]
    public void Numbers_MatchJson_ThroughTheirJsonText()
    {
        double[] doubles = [0, -0.0, 0.1 + 0.2, 1e21, 1e-7, 5e-324, double.MinValue, 123456789.123456789, 2.5, 4.35];
        float[] floats = [0.1f, 1.1f, -0.0f, float.MinValue, 3.4028235E+38f, 1.17549435E-38f, 16777217f, 0.3f, 2.71828f];
        decimal[] decimals = [0.1m, 1.10m, -0.0m, new decimal(0, 0, 0, true, 3), 79228162514264337593543950335m, 0.0000000000000000000000000001m, 1234567.890123456789m];
        var rows = new List<AllKinds>();
        for (var i = 0; i < Math.Max(doubles.Length, Math.Max(floats.Length, decimals.Length)); i++)
        {
            rows.Add(new AllKinds
            {
                Double = doubles[i % doubles.Length],
                Float = floats[i % floats.Length],
                Decimal = decimals[i % decimals.Length],
                NFloat = floats[(i + 1) % floats.Length],
                NDecimal = decimals[(i + 1) % decimals.Length],
                Long = long.MinValue + i,
                ULong = ulong.MaxValue - (ulong)i,
            });
        }

        var random = new Random(7);
        for (var i = 0; i < 500; i++)
        {
            rows.Add(new AllKinds
            {
                Double = (random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-30, 30)),
                Float = (float)((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-30, 30))),
                Decimal = new decimal(random.Next(), random.Next(), random.Next(), random.Next(2) == 0, (byte)random.Next(29)),
                Long = random.NextInt64(long.MinValue, long.MaxValue),
                ULong = (ulong)random.NextInt64() * 2,
            });
        }

        AssertParity(rows);
    }

    [Fact]
    public void Dates_MatchJson()
    {
        var rows = new List<AllKinds>();
        DateTime[] dates =
        [
            DateTime.MinValue, DateTime.MaxValue,
            new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Unspecified),
            new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Local),
            new DateTime(2024, 1, 2, 3, 4, 5, 120, DateTimeKind.Utc).AddTicks(30),
            new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(1),
            new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Local).AddTicks(1_000_000),
            new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        ];
        TimeSpan[] offsets = [TimeSpan.Zero, TimeSpan.FromHours(14), TimeSpan.FromHours(-12), new TimeSpan(5, 45, 0), new TimeSpan(-3, -30, 0)];
        for (var i = 0; i < dates.Length; i++)
        {
            var date = DateTime.SpecifyKind(dates[i], DateTimeKind.Unspecified);
            rows.Add(new AllKinds
            {
                DateTime = dates[i],
                NDateTime = dates[(i + 1) % dates.Length],
                // Offsets only where they keep the instant in range.
                DateTimeOffset = date.Year is > 1 and < 9999 ? new DateTimeOffset(date, offsets[i % offsets.Length]) : new DateTimeOffset(date, TimeSpan.Zero),
                NDateTimeOffset = i == 3 ? null : new DateTimeOffset(date, TimeSpan.Zero),
                DateOnly = DateOnly.FromDateTime(dates[i]),
            });
        }

        AssertParity(rows);
    }

    [Fact]
    public void IgnoreConditions_MatchJson()
    {
        AssertParity<Conditions>(
        [
            new(),
            new()
            {
                NeverString = "s", NeverInt = 0, NeverLevel = Level.Low, NullString = "n", DefaultInt = 1, DefaultDouble = -0.0, DefaultLong = -1,
                DefaultBool = true, DefaultDate = new DateTime(2020, 1, 1), DefaultString = "", DefaultNullableInt = 0,
                DefaultLevel = Level.High, DefaultNullableLevel = Level.Low,
            },
            new() { DefaultDouble = 0.5, DefaultNullableLevel = Level.High },
        ]);
    }

    [Fact]
    public void ContractShape_MatchesJson()
    {
        // Renamed and reordered keys, an included private getter, and no set-only, private-getter, static or indexer members.
        // Items of a derived type are written as the declared item type, with the overriding getter.
        AssertParity<Shape>(
        [
            new() { Id = 1, Name = "one", PrivateGetter = 4 },
            new DerivedShape { Id = 2, Name = null, Hidden = 9 },
        ]);
    }

    [Fact]
    public void InterfaceItemType_MatchesJson()
    {
        AssertParity<IItem>([new Item { Id = 1, Name = "a" }, new Item { Id = 2, Name = "b" }]);
    }

    [Fact]
    public void BenchShape_MatchesJson()
    {
        var random = new Random(42);
        var rows = Enumerable.Range(1, 2000).Select(i => new Employee
        {
            Id = i,
            Name = $"Name {random.Next(100)}",
            Title = "Engineer",
            Department = "Ünïcode Dept",
            Country = "Bulgaria",
            Salary = 70_000 + random.Next(40) * 1_000,
            Rating = Math.Round(2.5 + random.NextDouble() * 2.5, 1),
            Remote = random.Next(3) == 0,
            Hired = new DateTime(2012, 1, 1).AddDays(random.Next(5000)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        }).ToList();

        AssertParity(rows);
    }

    [Fact]
    public void NestedObjects_MatchJson()
    {
        var placed = new DateTime(2026, 5, 1, 9, 30, 0, 250);
        AssertParity<Order>(
        [
            new()
            {
                Id = 1, Note = "n",
                Billing = new() { City = "Sofia", Zip = 1000, Geo = new() { Lat = 42.7, Lng = 23.3 } },
                Shipping = new() { City = "Plovdiv" },
                Contact = new("Ann", Level.High), Placed = placed,
            },
            // Missing objects at every level: keys left out, and null for the Never property.
            new() { Id = 2 },
            new() { Id = 3, Billing = new(), Shipping = new() { Geo = new() }, Placed = placed },
            new() { Id = 4, Billing = new() { City = "Varna" }, Contact = new("", Level.Low) },
        ]);
    }

    [Fact]
    public void Collections_MatchJson()
    {
        AssertParity<WithCollections>(
        [
            new()
            {
                Id = 1, Numbers = [1, -2, int.MaxValue], Tags = ["a", "Ünïcode 😀", "lone \uD83D", ""],
                Addresses = [new() { City = "Sofia", Geo = new() { Lat = 1.5 } }, null, new()],
                Levels = [Level.High, (Level)77], Maybe = [1, null, 3], Dates = [new DateTime(2026, 1, 2, 3, 4, 5, 600)],
                Ids = [new Guid("0F8FAD5B-D9CB-469F-A165-70867728950E")], Grid = [[1, 2], null, []],
                Groups = [new() { Name = "g", Lines = ["x", "y"] }, new()], Weights = [0.1, -0.0],
                Scores = new() { ["math"] = 0.1, ["art"] = -0.0 }, Mixed = [1, "two", null, new Geo { Lat = 3 }],
                NeverList = ["x"], Lead = new() { Lines = [] },
            },
            // Missing collections: keys left out, and null for the Never property.
            new() { Id = 2 },
            new()
            {
                Id = 3, Numbers = [], Tags = [], Addresses = [], Levels = [], Maybe = [], Dates = [], Ids = [], Grid = [],
                Groups = [], Weights = [], Scores = [], Mixed = [], NeverList = [],
            },
        ]);
    }

    [Fact]
    public void ColumnKinds_TypeWhatTheyCan()
    {
        // Parity holds with JSON text too, so pin which values get typed columns.
        Assert.Equal(
        [
            "Id:Number", "Numbers:List", "Numbers[]:Number", "Tags:List", "Tags[]:String", "Addresses:List",
            "Addresses[]:Object", "Addresses[].City:String", "Addresses[].zip:Number", "Addresses[].Geo:Object",
            "Addresses[].Geo.Lat:Number", "Addresses[].Geo.Lng:Number", "Levels:List", "Levels[]:Number", "Maybe:List",
            "Maybe[]:Number", "Dates:List", "Dates[]:String", "Ids:List", "Ids[]:String", "Grid:List", "Grid[]:List",
            "Grid[][]:Number", "Groups:List", "Groups[]:Object", "Groups[].Name:String", "Groups[].Lines:List",
            "Groups[].Lines[]:String", "Weights:List", "Weights[]:Number", "Scores:Json", "Mixed:List", "Mixed[]:Json",
            "NeverList:List", "NeverList[]:String", "Lead:Object", "Lead.Name:String", "Lead.Lines:List",
            "Lead.Lines[]:String",
        ],
        ColumnKinds<WithCollections>());

        Assert.Equal(
        [
            "Id:Number", "Billing:Object", "Billing.City:String", "Billing.zip:Number", "Billing.Geo:Object",
            "Billing.Geo.Lat:Number", "Billing.Geo.Lng:Number", "Note:String", "Shipping:Object", "Shipping.City:String",
            "Shipping.zip:Number", "Shipping.Geo:Object", "Shipping.Geo.Lat:Number", "Shipping.Geo.Lng:Number",
            "Contact:Object", "Contact.Name:String", "Contact.Level:Number", "Placed:String",
        ],
        ColumnKinds<Order>());

        // A type inside itself is JSON text from its first repeat.
        Assert.Equal(["Id:Number", "Next:Json"], ColumnKinds<Node>());
    }

    [Fact]
    public void CollectionOfTheItemType_MatchesJson()
    {
        AssertParity<Tree>(
        [
            new() { Name = "root", Children = [new() { Name = "a", Children = [new() { Name = "a1" }] }, new() { Name = "b" }] },
            new() { Name = "leaf" },
        ]);
    }

    [Fact]
    public void ValuesWithoutAColumnKind_AreJsonText_MatchJson()
    {
        AssertParity<Untyped>(
        [
            new()
            {
                Letter = 'é', Span = new TimeSpan(1, 2, 3, 4, 5), Time = new TimeOnly(23, 59, 59, 999), Half = (Half)1.5,
                Big = Int128.MaxValue, Bytes = [1, 2, 255], Any = new Geo { Lat = 1 }, Point = new() { X = 7 },
                MaybePoint = new Point { X = -1 }, Named = Named.Two, Map = new() { ["a"] = 1, ["__proto__"] = 2 },
                Node = new() { Id = 1, Next = new() { Id = 2, Next = new() { Id = 3 } } },
                Poly = new PolymorphicDerived { Id = 4, More = 5 },
                Extra = new() { Id = 6, Extra = new() { ["x"] = 1 } }, Converted = new() { Level = Level.High },
            },
            new() { Any = "text" },
            new() { Any = 5, Node = new() { Id = 1 } },
        ]);

        Assert.Contains(ColumnarKind.Json, ColumnarSchema<Untyped>.TryEncode([new Untyped()], out var batch, out _)
            ? batch.Kinds.Select(k => k & ~ColumnarKind.MissingAsNull) : []);
        batch?.Dispose();
    }

    [Fact]
    public void ValueJsonCannotWrite_InACollection_FallsBackToJson()
    {
        // In a typed column and in JSON text.
        WithCollections[][] sets =
        [
            [new() { Id = 1 }, new() { Id = 2, Weights = [double.NaN] }],
            [new() { Id = 1 }, new() { Id = 2, Scores = new() { ["x"] = double.NaN } }],
        ];
        Assert.NotNull(ColumnarSchema<WithCollections>.Instance);
        foreach (var items in sets)
        {
            Assert.False(ColumnarSchema<WithCollections>.TryEncode(items, out _, out var data));
            Assert.Throws<ArgumentException>(() => JsonSerializer.Serialize(data, AppValueSerializer.GetDataTypeInfo<WithCollections>()));
        }
    }

    [Fact]
    public void PositionalRecord_MatchesJson()
    {
        AssertParity<Member>(
        [
            new(1, "Ivy", "Thomas", new DateOnly(2025, 10, 24), true),
            new(2, "Alice", "", new DateOnly(2026, 3, 30), false),
        ]);
    }

    [Fact]
    public void SameNestedType_InTwoProperties_IsNotRecursion()
    {
        Assert.NotNull(ColumnarSchema<Order>.Instance);
        Assert.True(ColumnarSchema<Order>.TryEncode([new Order()], out var batch, out _));
        using (batch)
        {
            var parents = batch.Names.Select((name, i) => batch.Parents[i] < 0 ? name : $"{batch.Names[batch.Parents[i]]}.{name}");
            Assert.Equal(
                ["Id", "Billing", "Billing.City", "Billing.zip", "Billing.Geo", "Geo.Lat", "Geo.Lng", "Note", "Shipping",
                    "Shipping.City", "Shipping.zip", "Shipping.Geo", "Geo.Lat", "Geo.Lng", "Contact", "Contact.Name",
                    "Contact.Level", "Placed"],
                parents);
        }
    }

    [Fact]
    public void EmptyData_EncodesNoRows()
    {
        AssertParity<AllKinds>([]);
    }

    [Fact]
    public void LazyData_IsEnumeratedOnce()
    {
        var enumerations = 0;
        IEnumerable<Texts> Rows()
        {
            enumerations++;
            yield return new Texts { A = "a" };
            yield return new Texts { B = "b" };
        }

        Assert.True(ColumnarSchema<Texts>.TryEncode(Rows(), out var batch, out var items));
        batch.Dispose();
        Assert.Equal(1, enumerations);
        Assert.Equal(2, items.Count());
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void LargeStrings_GrowTheCharBuffer()
    {
        var big = new string('x', 100_000) + "😀";
        AssertParity<Texts>([new() { A = big, B = big }, new() { A = "small" }]);
    }

    public static TheoryData<Type> UnsupportedTypes() =>
    [
        typeof(WithConverter), typeof(WithNumberHandling), typeof(WithTypeNumberHandling), typeof(WithExtensionData),
        typeof(PolymorphicBase), typeof(WithCallback), typeof(WithField), typeof(WithProtoKey), typeof(WithSkippedDefaultSpan),
        typeof(WithDuplicateNames), typeof(Dictionary<string, object>), typeof(string), typeof(object), typeof(List<int>),
    ];

    [Theory]
    [MemberData(nameof(UnsupportedTypes))]
    public void UnsupportedType_FallsBackToJson(Type type)
    {
        var schema = typeof(ColumnarSchema<>).MakeGenericType(type);
        Assert.Null(schema.GetProperty(nameof(ColumnarSchema<object>.Instance))!.GetValue(null));
        Assert.False(string.IsNullOrEmpty((string?)schema.GetProperty(nameof(ColumnarSchema<object>.UnsupportedReason))!.GetValue(null)));
    }

    [Fact]
    public void UnsupportedType_TryEncode_ReturnsTheDataUntouched()
    {
        var data = new List<WithConverter> { new() };
        Assert.False(ColumnarSchema<WithConverter>.TryEncode(data, out var batch, out var items));
        Assert.Null(batch);
        Assert.Same(data, items);
    }

    [Fact]
    public void NullItem_FallsBackToJson_WithTheItemsAlreadyRead()
    {
        IEnumerable<Texts?> Rows()
        {
            yield return new Texts { A = "a" };
            yield return null;
        }

        Assert.NotNull(ColumnarSchema<Texts>.Instance);
        Assert.False(ColumnarSchema<Texts>.TryEncode(Rows()!, out var batch, out var items));
        Assert.Null(batch);
        Assert.IsType<Texts[]>(items);
        Assert.Equal("[{\"A\":\"a\"},null]", JsonSerializer.Serialize(items, AppValueSerializer.GetDataTypeInfo<Texts>()));
    }

    public static TheoryData<double> NonFinite() => [double.NaN, double.PositiveInfinity, double.NegativeInfinity];

    // JSON cannot write these and throws; falling back keeps that behavior instead of sending them.
    [Theory]
    [MemberData(nameof(NonFinite))]
    public void NonFiniteNumber_FallsBackToJson(double value)
    {
        Assert.False(ColumnarSchema<WithDouble>.TryEncode([new() { Value = 1 }, new() { Value = value }], out _, out var doubles));
        Assert.False(ColumnarSchema<WithFloat>.TryEncode([new() { Value = (float)value }], out _, out _));
        Assert.False(ColumnarSchema<WithNullableDouble>.TryEncode([new() { Value = null }, new() { Value = value }], out _, out _));
        Assert.Throws<ArgumentException>(() => JsonSerializer.Serialize(doubles, AppValueSerializer.GetDataTypeInfo<WithDouble>()));
    }

    [Fact]
    public void Kinds_FlagMissingAsNull_OnlyForNeverConditions()
    {
        Assert.True(ColumnarSchema<Conditions>.TryEncode([new Conditions()], out var batch, out _));
        using (batch)
        {
            var flagged = batch.Names.Where((_, i) => (batch.Kinds[i] & ColumnarKind.MissingAsNull) != 0);
            Assert.Equal(["NeverString", "NeverInt", "NeverLevel"], flagged);
        }
    }

    // Each column as its path ("a.b", "[]" for elements) and kind.
    private static string[] ColumnKinds<T>() where T : class
    {
        Assert.True(ColumnarSchema<T>.TryEncode([], out var batch, out _), ColumnarSchema<T>.UnsupportedReason);
        using (batch)
        {
            var paths = new string[batch.Names.Length];
            for (var c = 0; c < paths.Length; c++)
            {
                var parent = batch.Parents[c];
                var name = batch.Names[c].Length == 0 ? "[]" : batch.Names[c];
                paths[c] = parent < 0 ? name : paths[parent] + (name == "[]" ? "" : ".") + name;
            }

            string[] kinds = ["Number", "Boolean", "String", "Object", "Json", "List"];
            return [.. paths.Select((path, c) => $"{path}:{kinds[batch.Kinds[c] & 7]}")];
        }
    }

    private static void AssertParity<T>(IReadOnlyList<T> items) where T : class
    {
        var json = JsonSerializer.Serialize(items, AppValueSerializer.GetDataTypeInfo<T>());
        Assert.True(ColumnarSchema<T>.TryEncode(items, out var batch, out _), ColumnarSchema<T>.UnsupportedReason ?? "data set rejected");
        using (batch)
        {
            Assert.Equal(Describe(FromJson(json)), Describe(Decode(batch)));
        }
    }

    // What JSON.parse gives: numbers are doubles parsed from the text (correctly rounded, like .NET's parser).
    private static List<List<(string Key, object? Value)>> FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateArray().Select(FromJsonObject)];
    }

    private static List<(string Key, object? Value)> FromJsonObject(JsonElement element)
        => [.. element.EnumerateObject().Select(p => (p.Name, FromJsonValue(p.Value)))];

    private static object? FromJsonValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => double.Parse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Object => FromJsonObject(value),
        JsonValueKind.Array => value.EnumerateArray().Select(FromJsonValue).ToList(),
        _ => throw new InvalidOperationException($"Unexpected {value.ValueKind}"),
    };

    // JS undefined: no key.
    private static readonly object Missing = new();

    // A transcription of decodeColumnarRows in igc-grid-lite-entry.js, including the single UTF-16 decode of all strings.
    private static List<List<(string Key, object? Value)>> Decode(ColumnarBatch batch)
    {
        var text = Encoding.Unicode.GetString(batch.CharBytes);
        var numbers = batch.Numbers.ToArray();
        var lengths = batch.Lengths.ToArray();
        var columnCount = batch.Names.Length;
        var slotAt = new int[columnCount];
        var textAt = new int[columnCount];
        var children = Enumerable.Range(0, columnCount).Select(_ => new List<int>()).ToArray();
        var itemColumns = new List<int>();
        int numberSlot = 0, lengthSlot = 0, textPosition = 0;
        for (var c = 0; c < columnCount; c++)
        {
            var kind = batch.Kinds[c] & 7;
            if (kind is ColumnarKind.String or ColumnarKind.Json or ColumnarKind.List)
            {
                slotAt[c] = lengthSlot;
                if (kind != ColumnarKind.List)
                {
                    textAt[c] = textPosition;
                    for (var i = 0; i < batch.Sizes[c]; i++)
                    {
                        textPosition += Math.Max(0, lengths[lengthSlot + i]);
                    }
                }

                lengthSlot += batch.Sizes[c];
            }
            else
            {
                slotAt[c] = numberSlot;
                numberSlot += batch.Sizes[c];
            }

            (batch.Parents[c] < 0 ? itemColumns : children[batch.Parents[c]]).Add(c);
        }

        var rows = Enumerable.Range(0, batch.Count).Select(_ => new List<(string, object?)>()).ToList();
        foreach (var c in itemColumns)
        {
            ValuesOf(c, [.. rows]);
        }

        return rows;

        object?[]? ValuesOf(int c, object?[]? targets = null)
        {
            var kind = batch.Kinds[c] & 7;
            var missing = (batch.Kinds[c] & ColumnarKind.MissingAsNull) != 0 ? null : Missing;
            var size = batch.Sizes[c];
            var at = slotAt[c];
            var values = targets is null ? new object?[size] : null;
            void Put(int i, object? value)
            {
                if (values is not null)
                {
                    values[i] = value;
                }
                else if (targets![i] is List<(string, object?)> target && value != Missing)
                {
                    target.Add((batch.Names[c], value));
                }
            }

            switch (kind)
            {
                case ColumnarKind.String or ColumnarKind.Json:
                    var position = textAt[c];
                    for (var i = 0; i < size; i++)
                    {
                        var length = lengths[at + i];
                        if (length < 0)
                        {
                            Put(i, missing);
                            continue;
                        }

                        var part = text.Substring(position, length);
                        position += length;
                        if (kind == ColumnarKind.Json)
                        {
                            using var parsed = JsonDocument.Parse(part);
                            Put(i, FromJsonValue(parsed.RootElement));
                        }
                        else
                        {
                            Put(i, part);
                        }
                    }

                    break;
                case ColumnarKind.List:
                    var elements = ValuesOf(children[c][0])!;
                    var element = 0;
                    for (var i = 0; i < size; i++)
                    {
                        var length = lengths[at + i];
                        if (length < 0)
                        {
                            Put(i, missing);
                            continue;
                        }

                        Put(i, elements.Skip(element).Take(length).ToList());
                        element += length;
                    }

                    break;
                case ColumnarKind.Object:
                    var objects = new object?[size];
                    for (var i = 0; i < size; i++)
                    {
                        objects[i] = double.IsNaN(numbers[at + i]) ? missing : new List<(string, object?)>();
                    }

                    foreach (var child in children[c])
                    {
                        ValuesOf(child, objects);
                    }

                    for (var i = 0; i < size; i++)
                    {
                        Put(i, objects[i]);
                    }

                    break;
                default:
                    for (var i = 0; i < size; i++)
                    {
                        var value = numbers[at + i];
                        Put(i, double.IsNaN(value) ? missing : kind == ColumnarKind.Boolean ? value == 1 : value);
                    }

                    break;
            }

            return values;
        }
    }

    private static string Describe(List<List<(string Key, object? Value)>> rows)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            Describe(row, text);
            text.AppendLine();
        }

        return text.ToString();
    }

    private static void Describe(List<(string Key, object? Value)> row, StringBuilder text)
    {
        foreach (var (key, value) in row)
        {
            text.Append(key).Append('=');
            Describe(value, text);
            text.Append("; ");
        }
    }

    private static void Describe(object? value, StringBuilder text)
    {
        switch (value)
        {
            case List<(string, object?)> nested:
                text.Append('{');
                Describe(nested, text);
                text.Append('}');
                break;
            case List<object?> array:
                text.Append('[');
                foreach (var item in array)
                {
                    Describe(item, text);
                    text.Append(", ");
                }

                text.Append(']');
                break;
            default:
                text.Append(value switch
                {
                    null => "null",
                    double d => $"number:{d.ToString("R", CultureInfo.InvariantCulture)}:{BitConverter.DoubleToInt64Bits(d):X16}",
                    bool b => $"boolean:{b}",
                    string s => $"string:{string.Join(' ', s.Select(ch => ((int)ch).ToString("X4", CultureInfo.InvariantCulture)))}",
                    _ => throw new InvalidOperationException(),
                });
                break;
        }
    }
}
