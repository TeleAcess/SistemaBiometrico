using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Application;
using Application.Services; 

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

//---Configuración del HttpClient---
builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5109/")
});

// Registramos los servicios del Backend
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IncidenciaService>();
builder.Services.AddScoped<CamaraService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddSingleton<PageHeaderState>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ReportService>();



await builder.Build().RunAsync();