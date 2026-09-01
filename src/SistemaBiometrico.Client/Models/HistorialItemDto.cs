namespace Application.Models;

public class HistorialItemDto
{
    public string Fecha { get; set; } =
        string.Empty;

    public string Hora { get; set; } =
        string.Empty;

    public string Nombre { get; set; } =
        string.Empty;

    public string Resultado { get; set; } =
        string.Empty;

    /*
     * Valor normalizado recibido desde backend:
     *
     * 0.00 = 0 %
     * 0.50 = 50 %
     * 1.00 = 100 %
     */
    public double NivelConfianza { get; set; }
}
