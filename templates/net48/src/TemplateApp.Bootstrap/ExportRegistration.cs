using TemplateApp.Core;

namespace TemplateApp.Bootstrap;

using Microsoft.Extensions.DependencyInjection;
using TemplateApp.Infrastructure;

/// <summary>ホストが所有する登録先へ業務単位で追加します。BuildServiceProviderはホストだけが呼びます。</summary>
public static class ExportRegistration
{
    public static IServiceCollection AddExportQuery(this IServiceCollection services, ValidatedAppSettings settings, string databaseName)
    {
        if (!settings.DatabaseNames.Contains(databaseName, StringComparer.OrdinalIgnoreCase))
            throw new InvalidRequestException("論理接続先が未登録です。");
        // 固定Fakeデータの変更点はこの登録だけ。業務Serviceや共通起動処理へ分岐を追加しない。
        var data = new QueryResult(new[] { "Id", "Name" },
            new[] { new object?[] { 1, "Sample" } }, settings.Limits);
        services.AddSingleton<ISqlSource, SqlFileSource>();
        services.AddSingleton<IQueryExecutor>(new FakeQueryExecutor(databaseName, data));
        services.AddSingleton<ICsvExporter, CsvFileExporter>();
        services.AddSingleton(settings.Limits);
        services.AddSingleton<ExportQueryService>();
        return services;
    }
}
