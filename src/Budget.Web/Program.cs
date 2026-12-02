using System.Globalization;
using Budget.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Budget.Web.App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// celá aplikace formátuje česky bez ohledu na jazyk prohlížeče
CultureInfo.DefaultThreadCurrentCulture = Format.Czech;
CultureInfo.DefaultThreadCurrentUICulture = Format.Czech;

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IBudgetStorage, LocalStorageBudgetStorage>();
builder.Services.AddScoped<FileDownloader>();
builder.Services.AddScoped<BudgetState>();

await builder.Build().RunAsync();
