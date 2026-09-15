using QRCoder;
using SistemaBiometrico.Api.DTOs;

namespace SistemaBiometrico.Api.Services;

public sealed class TunnelService
{
    private const string DefaultUrlFile =
        "/run/teleaccess-cloudflare/url";

    private const string AllowedHostSuffix =
        ".trycloudflare.com";

    private readonly ILogger<TunnelService> _logger;
    private readonly string _urlFile;


    public TunnelService(
        IConfiguration configuration,
        ILogger<TunnelService> logger)
    {
        _logger = logger;

        _urlFile =
            configuration["Tunnel:UrlFile"]
            ?? DefaultUrlFile;
    }


    public async Task<TunnelInfoDto> GetInfoAsync(
        CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(_urlFile))
            {
                return Unavailable(
                    "El túnel todavía no ha generado una URL.");
            }


            var raw =
                (await File.ReadAllTextAsync(
                    _urlFile,
                    ct))
                .Trim();


            if (!TryValidateTunnelUrl(
                raw,
                out var tunnelUri))
            {
                _logger.LogWarning(
                    "El archivo {UrlFile} contiene una URL de túnel inválida.",
                    _urlFile);

                return Unavailable(
                    "La URL generada por Cloudflare no es válida.");
            }


            var publicUrl =
                $"https://{tunnelUri.Host}";

            var loginUrl =
                $"{publicUrl}/login";


            DateTimeOffset updatedAtUtc;

            try
            {
                updatedAtUtc =
                    new DateTimeOffset(
                        File.GetLastWriteTimeUtc(
                            _urlFile));
            }
            catch
            {
                updatedAtUtc =
                    DateTimeOffset.UtcNow;
            }


            return new TunnelInfoDto(
                Available:
                    true,

                Url:
                    publicUrl,

                LoginUrl:
                    loginUrl,

                UpdatedAtUtc:
                    updatedAtUtc,

                Message:
                    "Túnel Cloudflare activo");
        }
        catch (OperationCanceledException)
            when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error consultando la URL de Cloudflare Tunnel.");

            return Unavailable(
                "No fue posible consultar el túnel.");
        }
    }


    public async Task<byte[]?> GetQrPngAsync(
        CancellationToken ct = default)
    {
        var info =
            await GetInfoAsync(ct);

        if (!info.Available ||
            string.IsNullOrWhiteSpace(
                info.LoginUrl))
        {
            return null;
        }


        /*
         * El QR apunta directamente a /login.
         *
         * ECCLevel.Q da una tolerancia razonable
         * ante lectura desde pantallas.
         */
        return PngByteQRCodeHelper
            .GetQRCode(
                info.LoginUrl,
                QRCodeGenerator.ECCLevel.Q,
                12);
    }


    private static bool TryValidateTunnelUrl(
        string raw,
        out Uri uri)
    {
        uri = null!;


        if (!Uri.TryCreate(
            raw,
            UriKind.Absolute,
            out var parsed))
        {
            return false;
        }


        if (!string.Equals(
            parsed.Scheme,
            Uri.UriSchemeHttps,
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }


        if (!string.IsNullOrWhiteSpace(
            parsed.UserInfo))
        {
            return false;
        }


        var host =
            parsed.IdnHost;


        if (!host.EndsWith(
            AllowedHostSuffix,
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }


        var prefix =
            host[
                ..^AllowedHostSuffix.Length];


        /*
         * Queremos exactamente un hostname Quick Tunnel:
         *
         * xxxx-yyyy.trycloudflare.com
         *
         * No aceptamos:
         *
         * evil.example.com
         * trycloudflare.com.evil.com
         */
        if (string.IsNullOrWhiteSpace(
                prefix)
            ||
            prefix.Contains('.'))
        {
            return false;
        }


        uri = parsed;

        return true;
    }


    private static TunnelInfoDto Unavailable(
        string message)
    {
        return new TunnelInfoDto(
            Available:
                false,

            Url:
                null,

            LoginUrl:
                null,

            UpdatedAtUtc:
                null,

            Message:
                message);
    }
}
