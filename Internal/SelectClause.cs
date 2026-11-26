using System.Text.Json.Nodes;

namespace PayloadCMS.DotNet.Internal;

/// <summary>
/// Represents a single field path in a <c>select</c> clause,
/// targeting either inclusion (<c>true</c>) or exclusion (<c>false</c>).
/// <para>Used internally by <see cref="PayloadCMS.DotNet.Query.SelectBuilder"/>.</para>
/// </summary>
internal class SelectClause
{
    private readonly string[] _segments;
    private readonly bool _value;

    public SelectClause(string[] segments, bool value)
    {
        _segments = segments;
        _value = value;
    }

    /// <summary>
    /// Builds the nested object structure for this field path.
    /// <para>e.g. segments <c>["group", "number"]</c> with <c>value = true</c>
    /// produces <c>{ "group": { "number": true } }</c>.</para>
    /// </summary>
    /// <returns>The nested field structure for this clause.</returns>
    public JsonObject Build()
    {
        var result = new JsonObject
        {
            [_segments[_segments.Length - 1]] = _value
        };

        for (int index = _segments.Length - 2; index >= 0; index--)
        {
            result = new JsonObject
            {
                [_segments[index]] = result
            };
        }

        return result;
    }
}
