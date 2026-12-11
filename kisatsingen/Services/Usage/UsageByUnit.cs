namespace kisatsingen.Services.Usage;

// One user's spend in one unit from Entra: a user who changed department
// during the month has one for each department.
public sealed record UnitSpend(Guid UserId, string? Company, string? Department, long QuotaUnits);

public sealed record UnitUsage(int ActiveUserCount, long QuotaUnits);

// A department in a company. Department is null for the users in the company
// without a department, and when IsSmallDepartments: then the row is the
// company's departments below UsageByUnit.MinimumGroupSize, merged.
public sealed record DepartmentUsage(string Company, string? Department, bool IsSmallDepartments, UnitUsage Usage);

// Use per company and department pair, as Entra names them. A department
// named like a company is not joined to that company: names cannot tell
// whether the two are the same unit.
//
// Every row has at least MinimumGroupSize active users, except SmallUnits.
// A company's departments below MinimumGroupSize merge into one row for the
// company. When that merged row is still below MinimumGroupSize, the spend
// moves into SmallUnits instead. The spend without a company is UnknownUnit,
// or also moves into SmallUnits when below MinimumGroupSize. SmallUnits is
// shown whatever its size, so the shares add up to All.
public sealed record UsageByUnit(UnitUsage All, IReadOnlyList<DepartmentUsage> Departments, UnitUsage? SmallUnits, UnitUsage? UnknownUnit)
{
    public const int MinimumGroupSize = 5;

    public static UsageByUnit Calculate(IReadOnlyCollection<UnitSpend> spends)
    {
        List<DepartmentUsage> departmentUsages = [];
        List<UnitSpend> smallUnitSpends = [];
        foreach (var company in spends.Where(spend => spend.Company is not null).GroupBy(spend => spend.Company!))
        {
            var departments = company.GroupBy(spend => spend.Department).ToList();
            departmentUsages.AddRange(departments
                .Where(IsLargeEnough)
                .Select(department => new DepartmentUsage(company.Key, department.Key, IsSmallDepartments: false, Sum(department))));

            var smallDepartmentSpends = departments.Where(department => !IsLargeEnough(department)).SelectMany(department => department).ToList();
            if (IsLargeEnough(smallDepartmentSpends))
            {
                departmentUsages.Add(new DepartmentUsage(company.Key, Department: null, IsSmallDepartments: true, Sum(smallDepartmentSpends)));
            }
            else
            {
                smallUnitSpends.AddRange(smallDepartmentSpends);
            }
        }

        var unknownUnitSpends = spends.Where(spend => spend.Company is null).ToList();
        var isUnknownUnitShown = IsLargeEnough(unknownUnitSpends);
        if (!isUnknownUnitShown)
        {
            smallUnitSpends.AddRange(unknownUnitSpends);
        }

        return new UsageByUnit(
            All: Sum(spends),
            Departments:
            [
                .. departmentUsages
                    .OrderByDescending(department => department.Usage.QuotaUnits)
                    .ThenBy(department => department.Company, StringComparer.Ordinal)
                    .ThenBy(department => department.IsSmallDepartments)
                    .ThenBy(department => department.Department, StringComparer.Ordinal),
            ],
            SmallUnits: SumIfAny(smallUnitSpends),
            UnknownUnit: isUnknownUnitShown ? Sum(unknownUnitSpends) : null);
    }

    private static bool IsLargeEnough(IEnumerable<UnitSpend> spends) =>
        spends.Select(spend => spend.UserId).Distinct().Count() >= MinimumGroupSize;

    private static UnitUsage? SumIfAny(IEnumerable<UnitSpend> spends)
    {
        var spendList = spends.ToList();
        return spendList.Count == 0 ? null : Sum(spendList);
    }

    private static UnitUsage Sum(IEnumerable<UnitSpend> spends)
    {
        var spendList = spends.ToList();
        return new UnitUsage(spendList.Select(spend => spend.UserId).Distinct().Count(), spendList.Sum(spend => spend.QuotaUnits));
    }
}
