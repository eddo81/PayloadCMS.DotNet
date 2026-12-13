using System.Text.Json.Nodes;
using PayloadCMS.DotNet.Internal.Extensions;

namespace PayloadCMS.DotNet.Public.Query;

/// <summary>
/// Builds filter conditions for a query, including nested <c>and</c> and <c>or</c> groups.
/// </summary>
public class WhereBuilder
{
    private readonly List<WhereClause> _clauses = new();
    private readonly List<WhereBuilder> _and = new();
    private readonly List<WhereBuilder> _or = new();

    /// <summary>
    /// Finds or creates the <see cref="WhereClause"/> for the given field.
    /// </summary>
    /// <param name="field">The field name.</param>
    /// <returns>The clause instance.</returns>
    private WhereClause GetOrCreateClause(string field)
    {
        var clause = _clauses.FirstOrDefault(clause => clause.Field == field);

        if (clause == null)
        {
            clause = new WhereClause(field);
            _clauses.Add(clause);
        }

        return clause;
    }

    /// <summary>
    /// Starts a condition for a field. The method called on the result chooses the comparison
    /// and adds the condition.
    /// <para>
    /// Several conditions can be added to the same field by calling this again with the same
    /// name. If the same comparison is added more than once, the most recently added value is used.
    /// </para>
    /// </summary>
    /// <param name="field">The field to filter.</param>
    /// <returns>A <see cref="FieldBuilder"/> for choosing the comparison.</returns>
    public FieldBuilder Field(string field)
    {
        return new FieldBuilder(this, field);
    }

    /// <summary>
    /// Sets the value of one comparison on a field.
    /// </summary>
    /// <param name="field">The field to filter.</param>
    /// <param name="op">The comparison's name on the wire, such as <c>equals</c>.</param>
    /// <param name="value">The value to compare against.</param>
    /// <returns>The current <see cref="WhereBuilder"/> instance.</returns>
    internal WhereBuilder Set(string field, string op, object? value)
    {
        var clause = GetOrCreateClause(field);

        clause.Set(op, value.ToNode());

        return this;
    }

    /// <summary>
    /// Adds a group of conditions that must all match.
    /// <para>
    /// Use this to combine conditions that need to be evaluated together. The group can
    /// contain additional <c>and</c> and <c>or</c> groups.
    /// </para>
    /// </summary>
    /// <param name="callback">Receives a <see cref="WhereBuilder"/> instance used to define the conditions in the group.</param>
    /// <returns>The current <see cref="WhereBuilder"/> instance.</returns>
    public WhereBuilder And(Action<WhereBuilder> callback)
    {
        var builder = new WhereBuilder();

        callback(builder);

        _and.Add(builder);

        return this;
    }

    /// <summary>
    /// Adds an alternative condition, where at least one alternative must match.
    /// <para>
    /// Each call adds one alternative. Conditions inside the same callback must all match
    /// for that alternative to match.
    /// An alternative can contain additional <c>and</c> and <c>or</c> groups.
    /// </para>
    /// </summary>
    /// <param name="callback">Receives a <see cref="WhereBuilder"/> instance used to define the conditions of the alternative.</param>
    /// <returns>The current <see cref="WhereBuilder"/> instance.</returns>
    public WhereBuilder Or(Action<WhereBuilder> callback)
    {
        var builder = new WhereBuilder();

        callback(builder);

        _or.Add(builder);

        return this;
    }

    /// <summary>
    /// Builds the final <c>where</c> object from all conditions and groups.
    /// </summary>
    /// <returns>The where object, or <c>null</c> if no conditions or groups were configured.</returns>
    internal JsonObject? Build()
    {
        if (_clauses.Count == 0 && _and.Count == 0 && _or.Count == 0)
        {
            return null;
        }

        var result = new JsonObject();

        foreach (var clause in _clauses)
        {
            foreach (var entry in clause.Build())
            {
                // A node can belong to one tree only, so it is attached as a copy.
                result[entry.Key] = entry.Value?.DeepClone();
            }
        }

        if (_and.Count > 0)
        {
            var levels = new JsonArray();

            foreach (var level in _and)
            {
                levels.Add(level.Build() ?? new JsonObject());
            }

            result["and"] = levels;
        }

        if (_or.Count > 0)
        {
            var levels = new JsonArray();

            foreach (var level in _or)
            {
                levels.Add(level.Build() ?? new JsonObject());
            }

            result["or"] = levels;
        }

        return result;
    }

    /// <summary>
    /// The operators applied to one field of a <c>where</c> level.
    /// </summary>
    private class WhereClause
    {
        /// <summary>The field the operators apply to.</summary>
        public readonly string Field;

        private readonly Dictionary<string, JsonNode?> _operators = new();

        public WhereClause(string field)
        {
            Field = field;
        }

        /// <summary>
        /// Sets the value compared against for an operator.
        /// <para>Setting an operator that is already set replaces its value.</para>
        /// </summary>
        /// <param name="op">The comparison's name on the wire, such as <c>equals</c>.</param>
        /// <param name="value">The value to compare against.</param>
        public void Set(string op, JsonNode? value)
        {
            _operators[op] = value;
        }

        /// <summary>
        /// Serializes the clause into a <c>field[operator]=value</c> structure.
        /// </summary>
        /// <returns>The field with each of its operators.</returns>
        public JsonObject Build()
        {
            var inner = new JsonObject();

            foreach (var (op, value) in _operators)
            {
                // A node can belong to one tree only, so it is attached as a copy.
                inner[op] = value?.DeepClone();
            }

            var result = new JsonObject
            {
                [Field] = inner
            };

            return result;
        }
    }
}
