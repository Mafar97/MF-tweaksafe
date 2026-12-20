using System.Text.Json;
using System.Text.Json.Serialization;

namespace TweakSafe.Core.Catalog;

// The on-disk shape of one tweak JSON file. See docs/ADDING_A_TWEAK.md.
internal sealed class TweakFile
{
    public string? Id { get; set; }
    public string? Category { get; set; }
    public string? Risk { get; set; }
    public bool Recommended { get; set; }
    public WindowsRange? Windows { get; set; }
    public string? Restart { get; set; }
    public List<ChangeFile>? Changes { get; set; }
    public Dictionary<string, TextFile>? Text { get; set; }
    public List<string>? Sources { get; set; }

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
}

internal sealed class WindowsRange
{
    public int? MinBuild { get; set; }
    public int? MaxBuild { get; set; }
}

internal sealed class ChangeFile
{
    public string? Key { get; set; }
    public string? Name { get; set; }
    public string? Type { get; set; }
    public JsonElement Value { get; set; }
    public JsonElement Default { get; set; }
}

internal sealed class TextFile
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? WhyModerate { get; set; }
}
