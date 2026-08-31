using Application;
using Application.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ============================================================
// HTTP CLIENT
// ============================================================

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(
        builder.Configuration["ApiBaseUrl"]
        ?? "http://localhost:5109/")
});

// ============================================================
// SERVICES
// ============================================================

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IncidenciaService>();
builder.Services.AddScoped<CamaraService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<BiometricService>();

builder.Services.AddSingleton<PageHeaderState>();

await builder.Build().RunAsync();
