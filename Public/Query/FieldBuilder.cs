namespace PayloadCMS.DotNet.Public.Query;

/// <summary>
/// Adds one condition for a field, chosen by its comparison method.
/// <para>Created by <see cref="WhereBuilder.Field"/>. Each method adds its condition and returns
/// the <see cref="WhereBuilder"/>, so further conditions can follow. To add several conditions
/// to one field, call <see cref="WhereBuilder.Field"/> again with the same field name.</para>
/// </summary>
public class FieldBuilder
{
    private readonly WhereBuilder _where;
    private readonly string _field;

    internal FieldBuilder(WhereBuilder where, string field)
    {
        _where = where;
        _field = field;
    }

    /// <summary>Matches when the field value equals the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsEqualTo(object? value)
    {
        return _where.Set(_field, "equals", value);
    }

    /// <summary>Matches when the field value does not equal the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsNotEqualTo(object? value)
    {
        return _where.Set(_field, "not_equals", value);
    }

    /// <summary>Matches when the field value is greater than the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsGreaterThan(object? value)
    {
        return _where.Set(_field, "greater_than", value);
    }

    /// <summary>Matches when the field value is greater than or equal to the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsGreaterThanOrEqualTo(object? value)
    {
        return _where.Set(_field, "greater_than_equal", value);
    }

    /// <summary>Matches when the field value is less than the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsLessThan(object? value)
    {
        return _where.Set(_field, "less_than", value);
    }

    /// <summary>Matches when the field value is less than or equal to the given value.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsLessThanOrEqualTo(object? value)
    {
        return _where.Set(_field, "less_than_equal", value);
    }

    /// <summary>Matches when the field value is one of the given values.</summary>
    /// <param name="values">The values to compare against. Throws if a value can't be sent as JSON,
    /// such as <c>NaN</c> or an object that references itself. Later changes to the list are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsIn<T>(IReadOnlyList<T> values)
    {
        return _where.Set(_field, "in", values);
    }

    /// <summary>Matches when the field value is none of the given values.</summary>
    /// <param name="values">The values to compare against. Throws if a value can't be sent as JSON,
    /// such as <c>NaN</c> or an object that references itself. Later changes to the list are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsNotIn<T>(IReadOnlyList<T> values)
    {
        return _where.Set(_field, "not_in", values);
    }

    /// <summary>Matches when the field, an array, contains every one of the given values.</summary>
    /// <param name="values">The values to compare against. Throws if a value can't be sent as JSON,
    /// such as <c>NaN</c> or an object that references itself. Later changes to the list are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder ContainsAll<T>(IReadOnlyList<T> values)
    {
        return _where.Set(_field, "all", values);
    }

    /// <summary>Matches when the field value contains the given string.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder Contains(object? value)
    {
        return _where.Set(_field, "contains", value);
    }

    /// <summary>Matches when the field value contains every word of the given string, in any order, case-insensitive.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsLike(object? value)
    {
        return _where.Set(_field, "like", value);
    }

    /// <summary>Matches when the field value does not match the given pattern.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsNotLike(object? value)
    {
        return _where.Set(_field, "not_like", value);
    }

    /// <summary>Matches when the field has a value (<c>true</c>) or has none (<c>false</c>).</summary>
    /// <param name="value">Whether the field must have a value. Defaults to <c>true</c>.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder Exists(bool value = true)
    {
        return _where.Set(_field, "exists", value);
    }

    /// <summary>Geo: matches when the point lies within the given polygon.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsWithin(object? value)
    {
        return _where.Set(_field, "within", value);
    }

    /// <summary>Geo: matches when the geometry intersects the given geometry.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder Intersects(object? value)
    {
        return _where.Set(_field, "intersects", value);
    }

    /// <summary>Geo: matches when the point is near the given coordinates.</summary>
    /// <param name="value">The value to compare against: a string, number, boolean, date, list or object.
    /// Throws if the value can't be sent as JSON, such as <c>NaN</c> or an object that references itself.
    /// Later changes to the value are ignored.</param>
    /// <returns>The <see cref="WhereBuilder"/> this condition was added to.</returns>
    public WhereBuilder IsNear(object? value)
    {
        return _where.Set(_field, "near", value);
    }
}
