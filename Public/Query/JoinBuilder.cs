using System.Text.Json.Nodes;

namespace PayloadCMS.DotNet.Public.Query;

/// <summary>
/// Builds options for a query's join fields, such as limits, sorting and filter conditions.
/// <para>Used through <see cref="QueryBuilder.Join"/>.</para>
/// </summary>
public class JoinBuilder
{
    private readonly List<JoinClause> _clauses = new();

    /// <summary>
    /// Finds or creates the <see cref="JoinClause"/> for the given join field.
    /// <para>Returns <c>null</c> if the join field name is empty, so the operation is skipped.</para>
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <returns>The clause instance, or <c>null</c> if <c>on</c> is empty.</returns>
    private JoinClause? GetOrCreateClause(string on)
    {
        if (string.IsNullOrEmpty(on))
        {
            return null;
        }

        var clause = _clauses.FirstOrDefault(clause => clause.On == on);

        if (clause == null)
        {
            clause = new JoinClause(on);
            _clauses.Add(clause);
        }

        return clause;
    }

    /// <summary>
    /// Limits the number of joined documents returned.
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="value">Maximum document count (default 10).</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Limit(string on, int value)
    {
        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            clause.Limit = value;
        }

        return this;
    }

    /// <summary>
    /// Sets the page of joined documents to retrieve (1-based).
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="value">The page number.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Page(string on, int value)
    {
        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            clause.Page = value;
        }

        return this;
    }

    /// <summary>
    /// Sorts joined documents ascending by the given field.
    /// <para>An empty field name is ignored.</para>
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="field">The field name to sort by.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Sort(string on, string field)
    {
        if (string.IsNullOrEmpty(field))
        {
            return this;
        }

        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            clause.Sort = field;
        }

        return this;
    }

    /// <summary>
    /// Sorts joined documents descending by the given field.
    /// <para>Automatically prefixes the field with <c>-</c> if needed.</para>
    /// <para>An empty field name is ignored.</para>
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="field">The field name to sort by.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder SortByDescending(string on, string field)
    {
        if (!string.IsNullOrEmpty(field) && !field.StartsWith('-'))
        {
            field = $"-{field}";
        }

        return Sort(on, field);
    }

    /// <summary>
    /// Toggles the count of joined documents in the response.
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="value">Whether to include the count. Defaults to <c>true</c>.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Count(string on, bool value = true)
    {
        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            clause.Count = value;
        }

        return this;
    }

    /// <summary>
    /// Adds filter conditions for the documents of a join field.
    /// <para>Repeated calls for the same join field add to the same set of conditions.</para>
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <param name="callback">Receives a <see cref="WhereBuilder"/> instance used to define the conditions.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Where(string on, Action<WhereBuilder> callback)
    {
        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            callback(clause.Where);
        }

        return this;
    }

    /// <summary>
    /// Switches off a single <c>Join Field</c>, so the server omits it from each document.
    /// <para>Overrides any other options set on the same field, whichever order they are
    /// called in.</para>
    /// </summary>
    /// <param name="on">The <c>Join Field</c> name.</param>
    /// <returns>The current <see cref="JoinBuilder"/> instance.</returns>
    public JoinBuilder Disable(string on)
    {
        var clause = GetOrCreateClause(on);

        if (clause != null)
        {
            clause.Disabled = true;
        }

        return this;
    }

    /// <summary>
    /// Builds the final <c>joins</c> object from all configured join fields.
    /// </summary>
    /// <returns>The <c>joins</c> object, or <c>null</c> if no join fields were configured.</returns>
    internal JsonObject? Build()
    {
        if (_clauses.Count == 0)
        {
            return null;
        }

        var result = new JsonObject();

        foreach (var clause in _clauses)
        {
            foreach (var kvp in clause.Build())
            {
                // A node can belong to one tree only, so it is attached as a copy.
                result[kvp.Key] = kvp.Value?.DeepClone();
            }
        }

        return result;
    }

    /// <summary>
    /// Accumulates join-scoped operations for a single <c>Join Field</c>.
    /// <para>Used internally by <see cref="JoinBuilder"/> to collect
    /// <c>limit</c>, <c>page</c>, <c>sort</c>, <c>count</c> and <c>where</c> per join target, or to
    /// switch that target off entirely.</para>
    /// </summary>
    private class JoinClause
    {
        /// <summary>The <c>Join Field</c> name this clause targets.</summary>
        public readonly string On;
        public int? Limit;
        public int? Page;
        public string? Sort;
        public bool? Count;

        /// <summary>The filter conditions for this join field's documents.</summary>
        public readonly WhereBuilder Where = new WhereBuilder();

        /// <summary>Whether this join field is switched off for the query.</summary>
        public bool Disabled;

        public JoinClause(string on)
        {
            On = on;
        }

        /// <summary>
        /// Collects the options configured for this join field.
        /// </summary>
        /// <returns>The options object that sits under the join field's name.</returns>
        private JsonObject Join()
        {
            var join = new JsonObject();

            if (Limit != null)
            {
                join["limit"] = Limit;
            }

            if (Page != null)
            {
                join["page"] = Page;
            }

            if (Sort != null)
            {
                join["sort"] = Sort;
            }

            if (Count != null)
            {
                join["count"] = Count;
            }

            var where = Where.Build();

            if (where != null)
            {
                join["where"] = where;
            }

            return join;
        }

        /// <summary>
        /// Serializes the clause into a Payload-compatible join structure.
        /// </summary>
        /// <returns>A nested object keyed by the join field name.</returns>
        public JsonObject Build()
        {
            JsonNode join = false;

            if (!Disabled)
            {
                join = Join();
            }

            var result = new JsonObject
            {
                [On] = join
            };

            return result;
        }
    }
}
