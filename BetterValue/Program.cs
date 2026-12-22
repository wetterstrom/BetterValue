using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using BetterValue;
using BetterValue.Service;

namespace BetterValue
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<App>("#app");
            builder.RootComponents.Add<HeadOutlet>("head::after");

            builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
            builder.Services.AddScoped<ICsvParserService, CsvParserService>();
            builder.Services.AddScoped<ITeamStatisticsAggregator, TeamStatisticsAggregator>();
            builder.Services.AddScoped<IPoissonService, PoissonService>();
            builder.Services.AddScoped<IHockeyCsvParserService, HockeyCsvParserService>();

            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            builder.Services.AddScoped<IExcelParserService, ExcelParserService>();
            builder.Services.AddScoped<HockeyPoissonService>();
            builder.Services.AddScoped<FixtureCsvParserService>();
            builder.Services.AddScoped<TennisCsvParserService>();
            builder.Services.AddScoped<TennisMarkovService>();
            builder.Services.AddScoped<OddsApiService>();
            builder.Services.AddScoped<AppStateService>();
            

            builder.Services.AddScoped(sp =>
            {
                var http = new HttpClient
                {
                    BaseAddress = new Uri("https://bettervalue-insight-worker.robinwetterstrom.workers.dev/")
                };
                return new MatchInsightService(http);
            });

            builder.Services.AddTransient<MatchInsightSession>();


            await builder.Build().RunAsync();
        }
    }
}
