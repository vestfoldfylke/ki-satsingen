using kisatsingen.Services.Usage;
using Xunit;

namespace kisatsingen.Tests.Services.Usage;

public sealed class UsageByUnitTests
{
    private const string County = "Vestfold fylkeskommune";
    private const string Education = "Utdanning";
    private const string Transport = "Samferdsel";

    [Fact]
    public void Sorts_the_departments_of_all_companies_by_quota_units()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Skoleutvikling", userCount: 5, quotaUnitsEach: 10),
            .. Users(Transport, "Kollektiv", userCount: 5, quotaUnitsEach: 20),
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 30),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal(
            [(Education, "Fagopplæring"), (Transport, "Kollektiv"), (Education, "Skoleutvikling")],
            usage.Departments.Select(department => (department.Company, department.Department)));
    }

    [Fact]
    public void Merges_the_departments_below_the_minimum_group_size_within_their_company()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 20),
            .. Users(Education, "Skoleutvikling", userCount: 3, quotaUnitsEach: 10),
            .. Users(Education, department: null, userCount: 2, quotaUnitsEach: 10),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal(
            [
                new DepartmentUsage(Education, "Fagopplæring", IsSmallDepartments: false, new UnitUsage(5, 100)),
                new DepartmentUsage(Education, Department: null, IsSmallDepartments: true, new UnitUsage(5, 50)),
            ],
            usage.Departments);
    }

    [Fact]
    public void Moves_the_small_departments_of_a_company_to_the_small_units_when_they_are_too_few_together()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 10),
            .. Users(Education, "Skoleutvikling", userCount: 3, quotaUnitsEach: 10),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal(("Fagopplæring", new UnitUsage(3, 30)), (Assert.Single(usage.Departments).Department, usage.SmallUnits));
    }

    [Fact]
    public void Merges_the_companies_below_the_minimum_group_size()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 10),
            .. Users(Transport, "Kollektiv", userCount: 2, quotaUnitsEach: 10),
            .. Users("Kultur", "Bibliotek", userCount: 1, quotaUnitsEach: 10),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal((Education, new UnitUsage(3, 30)), (Assert.Single(usage.Departments).Company, usage.SmallUnits));
    }

    [Fact]
    public void Keeps_the_spend_without_a_company_apart_as_an_unknown_unit()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 10),
            .. Users(company: null, department: null, userCount: 5, quotaUnitsEach: 7),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal((new UnitUsage(5, 35), new UnitUsage(10, 85)), (usage.UnknownUnit, usage.All));
    }

    [Fact]
    public void Merges_the_spend_without_a_company_into_the_small_units_when_below_the_minimum_group_size()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 10),
            new(Guid.NewGuid(), Company: null, Department: null, QuotaUnits: 7),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal((null, new UnitUsage(1, 7)), (usage.UnknownUnit, usage.SmallUnits));
    }

    [Fact]
    public void Counts_a_user_who_changed_department_once_when_merging_small_departments()
    {
        var fagopplaering = Users(Education, "Fagopplæring", userCount: 4, quotaUnitsEach: 10);
        var movedUser = fagopplaering[0].UserId;
        UnitSpend[] spends = [.. fagopplaering, new(movedUser, Education, "Skoleutvikling", QuotaUnits: 10)];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal(new UnitUsage(4, 50), usage.SmallUnits);
    }

    [Fact]
    public void Keeps_a_department_named_like_a_company_under_its_own_company()
    {
        UnitSpend[] spends =
        [
            .. Users(Education, "Fagopplæring", userCount: 5, quotaUnitsEach: 10),
            .. Users(County, Education, userCount: 5, quotaUnitsEach: 20),
        ];

        var usage = UsageByUnit.Calculate(spends);

        Assert.Equal(
            [(County, Education), (Education, "Fagopplæring")],
            usage.Departments.Select(department => (department.Company, department.Department)));
    }

    private static UnitSpend[] Users(string? company, string? department, int userCount, long quotaUnitsEach) =>
        [.. Enumerable.Range(0, userCount).Select(_ => new UnitSpend(Guid.NewGuid(), company, department, quotaUnitsEach))];
}
