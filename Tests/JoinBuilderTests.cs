using PayloadCMS.DotNet.Public.Enums;
using PayloadCMS.DotNet.Public.Query;

namespace Payload.CMS.Tests;

public class JoinBuilderTests
{
    private readonly QueryStringEncoder _encoder = new(addQueryPrefix: false, strictEncoding: false);

    [Fact]
    public void JoinBuilderShouldProduceCorrectNestedObjectStructure()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Where("posts", where => where.Field("author", Operator.Equals, "Alice"))
                    .SortByDescending("posts", "title")
                    .Limit("posts", 1);
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][limit]=1&joins[posts][sort]=-title&joins[posts][where][author][equals]=Alice";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldDisableASingleJoinField()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder => joinBuilder.Disable("posts"))
            .Build();

        // Payload tests joins[<field>] === 'false' per field. A top-level joins=false matches no
        // schema path and is discarded, so the field name has to be named.
        Assert.Equal("joins[posts]=false", _encoder.Stringify(params_));
    }

    [Fact]
    public void JoinBuilderShouldDisableOnlyTheNamedField()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Disable("posts")
                    .Limit("comments", 2);
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts]=false&joins[comments][limit]=2", actual);
    }

    [Fact]
    public void JoinBuilderDisableShouldOverrideOtherOptionsWhateverTheOrder()
    {
        var disableLast = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Limit("posts", 5)
                    .Sort("posts", "title")
                    .Disable("posts");
            })
            .Build();

        var disableFirst = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Disable("posts")
                    .Limit("posts", 5)
                    .Sort("posts", "title");
            })
            .Build();

        // Disabling a field and configuring it are mutually exclusive on the wire, so Disable wins
        // either way rather than depending on call order.
        Assert.Equal("joins[posts]=false", _encoder.Stringify(disableLast));
        Assert.Equal("joins[posts]=false", _encoder.Stringify(disableFirst));
    }

    [Fact]
    public void JoinBuilderDisableShouldOverrideWhereWhateverTheOrder()
    {
        var disableLast = new QueryBuilder()
            .Join(joinBuilder => joinBuilder
                .Where("posts", where => where.Field("status", Operator.Equals, "published"))
                .Disable("posts"))
            .Build();

        var disableFirst = new QueryBuilder()
            .Join(joinBuilder => joinBuilder
                .Disable("posts")
                .Where("posts", where => where.Field("status", Operator.Equals, "published")))
            .Build();

        Assert.Equal("joins[posts]=false", _encoder.Stringify(disableLast));
        Assert.Equal("joins[posts]=false", _encoder.Stringify(disableFirst));
    }

    [Fact]
    public void JoinBuilderDisableShouldKeepTheFieldsPosition()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder => joinBuilder
                .Limit("posts", 1)
                .Limit("comments", 2)
                .Disable("posts"))
            .Build();

        Assert.Equal("joins[posts]=false&joins[comments][limit]=2", _encoder.Stringify(params_));
    }

    [Fact]
    public void JoinBuilderWhereWithNoConditionsShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder => joinBuilder.Where("posts", where => { }))
            .Build();

        Assert.Equal("", _encoder.Stringify(params_));
    }

    [Fact]
    public void JoinBuilderShouldIgnoreDisableWithAnEmptyFieldName()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder => joinBuilder.Disable(""))
            .Build();

        Assert.Equal("", _encoder.Stringify(params_));
    }

    [Fact]
    public void JoinBuilderShouldOverwriteDuplicateResults()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Where("posts", where => where.Field("author", Operator.Equals, "Alice"))
                    .Where("posts", where => where.Field("author", Operator.Equals, "Bob"));
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts][where][author][equals]=Bob", actual);
    }

    [Fact]
    public void JoinBuilderShouldOmitEmptyValues()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.Sort("posts", "");
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void JoinBuilderShouldSupportMultipleJoinFields()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Limit("posts", 5)
                    .Sort("posts", "title")
                    .Count("comments")
                    .Limit("comments", 10);
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][limit]=5&joins[posts][sort]=title&joins[comments][limit]=10&joins[comments][count]=true";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldIgnoreInvalidOperationsButKeepValidOnes()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Sort("posts", "")
                    .Limit("posts", 3);
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts][limit]=3", actual);
    }

    [Fact]
    public void JoinBuilderShouldAccumulateAcrossMultipleJoinCalls()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.Limit("posts", 2);
            })
            .Join(joinBuilder =>
            {
                joinBuilder.SortByDescending("posts", "title");
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts][limit]=2&joins[posts][sort]=-title", actual);
    }

    [Fact]
    public void JoinBuilderSortByDescendingWithEmptyFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.SortByDescending("posts", "");
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void JoinBuilderSortByDescendingWithNullFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.SortByDescending("posts", null!);
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void JoinBuilderSortByDescendingWithAlreadyPrefixedFieldShouldNotDoublePrefix()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.SortByDescending("posts", "-title");
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts][sort]=-title", actual);
    }

    [Fact]
    public void JoinBuilderSortByDescendingWithEmptyFieldShouldNotCreateAClause()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Limit("posts", 2)
                    .SortByDescending("posts", "");
            })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("joins[posts][limit]=2", actual);
    }

    [Fact]
    public void JoinBuilderShouldAccumulateMultipleWhereOnDifferentFields()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Where("posts", where => where.Field("status", Operator.Equals, "published"))
                    .Where("posts", where => where.Field("author", Operator.Equals, "Alice"));
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][where][status][equals]=published&joins[posts][where][author][equals]=Alice";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldSupportNestedAndGroups()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.Where("posts", where => where
                    .And(first => first.Field("status", Operator.Equals, "published"))
                    .And(second => second.Field("author", Operator.Equals, "Alice")));
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][where][and][0][status][equals]=published&joins[posts][where][and][1][author][equals]=Alice";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldSupportNestedOrGroups()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.Where("posts", where => where
                    .Or(first => first.Field("author", Operator.Equals, "Alice"))
                    .Or(second => second.Field("author", Operator.Equals, "Bob")));
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][where][or][0][author][equals]=Alice&joins[posts][where][or][1][author][equals]=Bob";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldSupportComplexNestedAndOrCombinations()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder.Where("posts", where => where
                    .And(first => first.Field("status", Operator.Equals, "published"))
                    .And(second => second
                        .Or(inner => inner.Field("author", Operator.Equals, "Alice"))
                        .Or(other => other.Field("author", Operator.Equals, "Bob"))));
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][where][and][0][status][equals]=published&joins[posts][where][and][1][or][0][author][equals]=Alice&joins[posts][where][and][1][or][1][author][equals]=Bob";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldCombineWhereWithOtherJoinOperations()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Where("posts", where => where.Field("status", Operator.Equals, "published"))
                    .Limit("posts", 5)
                    .Sort("posts", "createdAt");
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][limit]=5&joins[posts][sort]=createdAt&joins[posts][where][status][equals]=published";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void JoinBuilderShouldAccumulateWhereAndAndOnTheSameJoinField()
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder =>
            {
                joinBuilder
                    .Where("posts", where => where.Field("status", Operator.Equals, "published"))
                    .Where("posts", where => where
                        .And(first => first.Field("rating", Operator.GreaterThan, 3))
                        .And(second => second.Field("featured", Operator.Equals, true)));
            })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "joins[posts][where][status][equals]=published&joins[posts][where][and][0][rating][greater_than]=3&joins[posts][where][and][1][featured][equals]=true";

        Assert.Equal(expected, actual);
    }
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void JoinBuilderWhereWithNoJoinFieldShouldProduceNoOutput(string? on)
    {
        var params_ = new QueryBuilder()
            .Join(joinBuilder => joinBuilder.Where(on!, where => where.Field("status", Operator.Equals, "published")))
            .Build();

        Assert.Equal("", _encoder.Stringify(params_));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void JoinBuilderWhereWithNoJoinFieldShouldNotRunTheCallback(string? on)
    {
        var callbackRan = false;

        new QueryBuilder()
            .Join(joinBuilder => joinBuilder.Where(on!, where => { callbackRan = true; }));

        Assert.False(callbackRan);
    }
}
