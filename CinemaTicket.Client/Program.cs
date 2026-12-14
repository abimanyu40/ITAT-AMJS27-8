using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using CinemaTicket.Client;
using CinemaTicket.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri("http://localhost:5047")
});

builder.Services.AddScoped<AuthSessionService>();

var host = builder.Build();

var auth = host.Services.GetRequiredService<AuthSessionService>();
await auth.InitializeAsync();

await host.RunAsync();
