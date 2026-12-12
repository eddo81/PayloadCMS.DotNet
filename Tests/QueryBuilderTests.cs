using PayloadCMS.DotNet.Public.Enums;
using PayloadCMS.DotNet.Public.Extensions;
using PayloadCMS.DotNet.Public.Query;

namespace Payload.CMS.Tests;

public class QueryBuilderTests
{
    private readonly QueryStringEncoder _encoder = new(addQueryPrefix: false, strictEncoding: false);

    [Fact]
    public void SortAndSortByDescendingShouldSerializeAsCommaSeparatedList()
    {
        var params_ = new QueryBuilder()
            .Sort("date")
            .SortByDescending("title")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=date,-title", actual);
    }

    [Fact]
    public void SortWithEmptyFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Sort("")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void SortWithEmptyFieldShouldNotAddSeparatorBetweenValidFields()
    {
        var params_ = new QueryBuilder()
            .Sort("date")
            .Sort("")
            .Sort("title")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=date,title", actual);
    }

    [Fact]
    public void SortWithNullFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Sort(null!)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void SortWithNullFieldShouldNotAddTrailingSeparator()
    {
        var params_ = new QueryBuilder()
            .Sort("date")
            .Sort(null!)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=date", actual);
    }

    [Fact]
    public void SortByDescendingWithEmptyFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .SortByDescending("")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void SortByDescendingWithNullFieldShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .SortByDescending(null!)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void SortByDescendingWithAlreadyPrefixedFieldShouldNotDoublePrefix()
    {
        var params_ = new QueryBuilder()
            .SortByDescending("-title")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=-title", actual);
    }

    [Fact]
    public void SortByDescendingWithEmptyFieldShouldNotAddSeparatorBetweenValidFields()
    {
        var params_ = new QueryBuilder()
            .Sort("date")
            .SortByDescending("")
            .SortByDescending("title")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=date,-title", actual);
    }

    [Fact]
    public void LocaleAndFallbackLocaleShouldSerialize()
    {
        var params_ = new QueryBuilder()
            .Locale("sv")
            .FallbackLocale("en")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("locale=sv&fallback-locale=en", actual);
    }

    [Fact]
    public void LocaleWithEmptyValueShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Locale("")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void LocaleWithNullValueShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Locale(null!)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void FallbackLocaleWithEmptyValueShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .FallbackLocale("")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void FallbackLocaleWithNullValueShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .FallbackLocale(null!)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void EmptyLocaleShouldNotSuppressOtherParameters()
    {
        var params_ = new QueryBuilder()
            .Locale("")
            .Limit(5)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("limit=5", actual);
    }

    [Fact]
    public void SortWithWhitespaceFieldShouldBeSentAsGiven()
    {
        var params_ = new QueryBuilder()
            .Sort(" ")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("sort=%20", actual);
    }

    [Fact]
    public void PopulateShouldSerializeAsCollectionKeyedSelectShape()
    {
        var params_ = new QueryBuilder()
            .Populate("users", new[] { "name" })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("populate[users][name]=true", actual);
    }

    [Fact]
    public void PopulateShouldSupportMultipleCollections()
    {
        var params_ = new QueryBuilder()
            .Populate("users", new[] { "name" })
            .Populate("boards", new[] { "title" })
            .Build();

        var actual = TestHelpers.Normalize(_encoder.Stringify(params_));
        var expected = TestHelpers.Normalize("populate[users][name]=true&populate[boards][title]=true");

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void PopulateRepeatedCallsForSameCollectionShouldMergeAdditively()
    {
        var params_ = new QueryBuilder()
            .Populate("users", new[] { "name" })
            .Populate("users", new[] { "avatar" })
            .Build();

        var actual = TestHelpers.Normalize(_encoder.Stringify(params_));
        var expected = TestHelpers.Normalize("populate[users][name]=true&populate[users][avatar]=true");

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void PopulateShouldExpandDotNotationIntoNestedShape()
    {
        var params_ = new QueryBuilder()
            .Populate("users", new[] { "group.number" })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("populate[users][group][number]=true", actual);
    }

    [Fact]
    public void PopulateWithEmptyCollectionSlugShouldBeSkipped()
    {
        var params_ = new QueryBuilder()
            .Populate("", new[] { "name" })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void DraftShouldSerializeAsLowercaseBoolean()
    {
        var params_ = new QueryBuilder()
            .Draft(true)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("draft=true", actual);
    }

    [Fact]
    public void TrashShouldSerializeAsLowercaseBoolean()
    {
        var params_ = new QueryBuilder()
            .Trash(true)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("trash=true", actual);
    }

    [Fact]
    public void AutosaveShouldSerializeAsLowercaseBoolean()
    {
        var params_ = new QueryBuilder()
            .Autosave(true)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("autosave=true", actual);
    }

    [Fact]
    public void AddCustomParamShouldSerializeArbitraryKeyValue()
    {
        var params_ = new QueryBuilder()
            .AddCustomParam("myParam", "myValue")
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("myParam=myValue", actual);
    }

    [Fact]
    public void AddCustomParamShouldOverrideBuiltInOnCollision()
    {
        var params_ = new QueryBuilder()
            .Limit(5)
            .AddCustomParam("limit", 10)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("limit=10", actual);
    }

    [Fact]
    public void PaginationShouldSerializeAsLowercaseBoolean()
    {
        var params_ = new QueryBuilder()
            .Pagination(false)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("pagination=false", actual);
    }

    [Fact]
    public void WhereWithNestedOrGroupShouldFlattenCorrectly()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first.Field("title", Operator.Equals, "foo"))
                .Or(second => second.Field("title", Operator.Equals, "bar")))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "where[or][0][title][equals]=foo&where[or][1][title][equals]=bar";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MixedLogicalNestingAndContainingOrShouldFlattenCorrectly()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .And(first => first.Field("status", Operator.Equals, "published"))
                .And(second => second
                    .Or(inner => inner.Field("title", Operator.Equals, "foo"))
                    .Or(other => other.Field("title", Operator.Equals, "bar"))))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = string.Join("&", new[]
        {
            "where[and][0][status][equals]=published",
            "where[and][1][or][0][title][equals]=foo",
            "where[and][1][or][1][title][equals]=bar"
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MultipleWhereCallsShouldMergeFieldsCorrectly()
    {
        var params_ = new QueryBuilder()
            .Where(where => where.Field("title", Operator.Equals, "foo"))
            .Where(where => where.Field("status", Operator.Equals, "published"))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "where[title][equals]=foo&where[status][equals]=published";

        Assert.Equal(TestHelpers.Normalize(expected), TestHelpers.Normalize(actual));
    }

    [Fact]
    public void OrGroupsShouldProduceCorrectNestedTree()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first.Field("title", Operator.Equals, "foo"))
                .Or(second => second.Field("status", Operator.Equals, "published")))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "where[or][0][title][equals]=foo&where[or][1][status][equals]=published";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void QueryBuilderShouldOverwriteWhereResultInsteadOfMerging()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Field("title", Operator.Equals, "foo")
                .Field("title", Operator.Equals, "bar"))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[title][equals]=bar", actual);
    }

    [Fact]
    public void WhereSeveralOperatorsOnOneFieldShouldShareTheField()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Field("views", Operator.GreaterThan, 10)
                .Field("views", Operator.LessThan, 600))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[views][greater_than]=10&where[views][less_than]=600", actual);
    }

    [Fact]
    public void WhereOrElementShouldHoldSeveralConditions()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first
                    .Field("author", Operator.Equals, "alice")
                    .Field("featured", Operator.Equals, true))
                .Or(second => second.Field("rating", Operator.GreaterThan, 4)))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = string.Join("&", new[]
        {
            "where[or][0][author][equals]=alice",
            "where[or][0][featured][equals]=true",
            "where[or][1][rating][greater_than]=4"
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void WhereRepeatedOrCallsShouldAddElements()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first.Field("title", Operator.Equals, "foo"))
                .Or(second => second.Field("title", Operator.Equals, "bar")))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[or][0][title][equals]=foo&where[or][1][title][equals]=bar", actual);
    }

    [Fact]
    public void WhereShouldWriteFieldsBeforeAndAndOrGroups()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first.Field("title", Operator.Equals, "foo"))
                .And(second => second.Field("views", Operator.GreaterThan, 10))
                .Field("status", Operator.Equals, "published"))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = string.Join("&", new[]
        {
            "where[status][equals]=published",
            "where[and][0][views][greater_than]=10",
            "where[or][0][title][equals]=foo"
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void EmptyInListShouldBeSent()
    {
        var params_ = new QueryBuilder()
            .Where(where => where.Field("title", Operator.In, new List<object?>()))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[title][in][]", actual);
    }

    [Fact]
    public void EmptyInListInsideOrShouldKeepItsElement()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => first.Field("title", Operator.In, new List<object?>()))
                .Or(second => second.Field("views", Operator.Equals, 1)))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "where[or][0][title][in][]&where[or][1][views][equals]=1";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void WhereWithNoConditionsShouldProduceNoOutput()
    {
        var params_ = new QueryBuilder()
            .Where(where => { })
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("", actual);
    }

    [Fact]
    public void TopLevelParametersShouldFollowAFixedOrderWhateverTheCallOrder()
    {
        var params_ = new QueryBuilder()
            .AddCustomParam("draft", true)
            .Join(join => join.Limit("comments", 5))
            .Where(where => where.Field("title", Operator.Equals, "foo"))
            .Populate("users", new[] { "name" })
            .Select(new[] { "title" })
            .FallbackLocale("en")
            .Locale("sv")
            .Depth(1)
            .Sort("title")
            .Pagination(false)
            .Page(2)
            .Limit(10)
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = string.Join("&", new[]
        {
            "limit=10",
            "page=2",
            "pagination=false",
            "sort=title",
            "depth=1",
            "locale=sv",
            "fallback-locale=en",
            "select[title]=true",
            "populate[users][name]=true",
            "where[title][equals]=foo",
            "joins[comments][limit]=5",
            "draft=true"
        });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void AddCustomParamCollidingWithABuiltInShouldKeepTheBuiltInsPosition()
    {
        var params_ = new QueryBuilder()
            .Limit(5)
            .Page(2)
            .AddCustomParam("limit", 10)
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("limit=10&page=2", actual);
    }

    [Fact]
    public void PopulateCollectionsShouldKeepTheOrderOfTheirFirstCall()
    {
        var params_ = new QueryBuilder()
            .Populate("users", new[] { "name" })
            .Populate("media", new[] { "alt" })
            .Populate("users", new[] { "email" })
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "populate[users][name]=true&populate[users][email]=true&populate[media][alt]=true";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void WhereFieldsFromSeparateWhereCallsShouldKeepCallOrder()
    {
        var params_ = new QueryBuilder()
            .Where(where => where.Field("title", Operator.Equals, "foo"))
            .Where(where => where.Field("status", Operator.Equals, "published"))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[title][equals]=foo&where[status][equals]=published", actual);
    }

    [Fact]
    public void WhereRewrittenOperatorShouldKeepTheFieldAndOperatorPosition()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Field("views", Operator.GreaterThan, 1)
                .Field("title", Operator.Equals, "foo")
                .Field("views", Operator.LessThan, 9)
                .Field("views", Operator.GreaterThan, 5))
            .Build();

        var actual = _encoder.Stringify(params_);
        var expected = "where[views][greater_than]=5&where[views][less_than]=9&where[title][equals]=foo";

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void WhereEmptyOrGroupShouldKeepItsIndex()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .Or(first => { })
                .Or(second => second.Field("title", Operator.Equals, "bar")))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[or][1][title][equals]=bar", actual);
    }

    [Fact]
    public void WhereEmptyAndGroupShouldKeepItsIndex()
    {
        var params_ = new QueryBuilder()
            .Where(where => where
                .And(first => { })
                .And(second => second.Field("title", Operator.Equals, "bar")))
            .Build();

        var actual = _encoder.Stringify(params_);

        Assert.Equal("where[and][1][title][equals]=bar", actual);
    }
}
