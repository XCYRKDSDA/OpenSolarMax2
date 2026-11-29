// 文件夹驱动的用例发现
//
// 为数据驱动测试枚举用例文件夹，按测试类名定位输出目录下的 TestData/<类名>/，
// 把每个子文件夹的名称作为一个用例参数返回，以便任何采用文件夹用例约定的测试工程使用。

using System.Reflection;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 枚举输出目录下 TestData/&lt;测试类名&gt;/ 的子文件夹，把每个子文件夹名称作为一个用例参数。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class TestCaseFoldersAttribute : DataAttribute
{
    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(
        MethodInfo testMethod,
        DisposalTracker disposalTracker
    )
    {
        var className = testMethod.DeclaringType!.Name;
        var root = Path.Combine(AppContext.BaseDirectory, "TestData", className);
        IReadOnlyCollection<ITheoryDataRow> rows = Directory
            .EnumerateDirectories(root)
            .OrderBy(d => d, StringComparer.Ordinal)
            .Select(d => (ITheoryDataRow)new TheoryDataRow(Path.GetFileName(d)))
            .ToList();
        return ValueTask.FromResult(rows);
    }

    public override bool SupportsDiscoveryEnumeration() => true;
}
