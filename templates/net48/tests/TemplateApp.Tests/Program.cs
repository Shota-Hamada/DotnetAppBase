using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

// 追加の依存を使わず、各責務の試験を登録して件数と終了コードを返す実行入口。
internal static partial class Program
{
    private static async Task<int> Main()
    {
        CoreCases();
        FileCases();
        IntegrationCases();
        CliCases();
        int failed = 0;
        foreach (var test in Cases)
        {
            try { await test.Run(); Console.WriteLine("PASS " + test.Name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL " + test.Name + " " + ex); }
        }
        Console.WriteLine($"総数={Cases.Count} 成功={Cases.Count - failed} 失敗={failed}");
        return failed == 0 ? 0 : 1;
    }

}
