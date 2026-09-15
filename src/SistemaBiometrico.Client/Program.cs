using Application;
using Application.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder =
    WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>(
    "#app");

builder.RootComponents.Add<HeadOutlet>(
    "head::after");


// ============================================================
// HTTP CLIENT
// ============================================================

/*
 * DESARROLLO:
 *
 * appsettings.Development.json puede utilizar:
 *
 * http://localhost:5109/
 *
 *
 * PRODUCCIÓN LOCAL:
 *
 * appsettings.json utiliza:
 *
 * api/
 *
 * El navegador llama:
 *
 * http://127.0.0.1:8080/api/...
 *
 * y nginx hace reverse proxy hacia:
 *
 * http://127.0.0.1:5109/...
 *
 * Esto mantiene frontend y API bajo el mismo origen.
 */

var configuredApiBase =
    builder.Configuration[
        "ApiBaseUrl"]?
    .Trim();


Uri apiBaseAddress;


if (
    !string.IsNullOrWhiteSpace(
        configuredApiBase)
    &&
    Uri.TryCreate(
        configuredApiBase,
        UriKind.Absolute,
        out var absoluteApiBase))
{
    apiBaseAddress =
        absoluteApiBase;
}
else
{
    var frontendBase =
        new Uri(
            builder.HostEnvironment
                .BaseAddress);

    var relativeApiBase =
        string.IsNullOrWhiteSpace(
            configuredApiBase)
            ? "api/"
            : configuredApiBase
                .TrimStart('/');

    apiBaseAddress =
        new Uri(
            frontendBase,
            relativeApiBase);
}


builder.Services.AddScoped(
    _ =>
        new HttpClient
        {
            BaseAddress =
                apiBaseAddress
        });


// ============================================================
// SERVICES
// ============================================================

builder.Services.AddScoped<AuthService>();

builder.Services.AddScoped<
    IncidenciaService>();

builder.Services.AddScoped<
    CamaraService>();

builder.Services.AddScoped<
    DashboardService>();

builder.Services.AddScoped<
    ProfileService>();

builder.Services.AddScoped<
    AccountService>();

builder.Services.AddScoped<
    ReportService>();

builder.Services.AddScoped<
    BiometricService>();


builder.Services.AddScoped<
    CloudflareTunnelService>();

builder.Services.AddSingleton<
    PageHeaderState>();


await builder
    .Build()
    .RunAsync();
