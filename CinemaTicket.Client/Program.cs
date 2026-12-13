using CinemaTicket.Client;
using CinemaTicket.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// URL backend dibaca dari wwwroot/appsettings.json (ApiBaseUrl)
var apiUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5047";

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiUrl) });
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ApiClient>();

var host = builder.Build();
await host.Services.GetRequiredService<AuthService>().InitAsync();   // pulihkan sesi login dari localStorage
await host.RunAsync();