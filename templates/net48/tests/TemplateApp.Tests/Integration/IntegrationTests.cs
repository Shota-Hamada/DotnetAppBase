using TemplateApp.Core;
using TemplateApp.Infrastructure;
using System.Globalization;
using System.Text;

namespace TemplateApp.Tests;

internal static partial class Program
{
    private static void IntegrationCases()
    {
        Cases.Add(("T01 Fake縦断と複数行", async () =>
        {
            using var files = new Files();
            var service = new ExportQueryService(new SqlFileSource(), new FakeQueryExecutor("db", Result(new object?[] { 1, "x" }, new object?[] { 2, null })), new CsvFileExporter(), Limits);
            var result = await service.ExecuteAsync(files.Request(), null, default);
            Equal(2, result.RowCount);
            Equal(files.Csv, result.CsvPath);
            Equal("41-2C-42-0D-0A-31-2C-78-0D-0A-32-2C-0D-0A", BitConverter.ToString(File.ReadAllBytes(files.Csv)));
        }));
    }
}
