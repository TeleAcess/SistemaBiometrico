namespace Application.Models;


//
// ============================================================
// USUARIO DISPONIBLE PARA FILTRO DE HISTORIAL
// ============================================================
//
// Representa una opción del selector de usuarios biométricos.
//
// Ejemplo:
//
// Usuario biométrico
// ┌──────────────────────────────┐
// │ Sebastian Briones          ▼ │
// └──────────────────────────────┘
//

public class HistorialUsuarioFiltroDto
{
    public int UsuarioModeloIAId { get; set; }

    public string Nombre { get; set; } =
        string.Empty;
}


//
// ============================================================
// RESPUESTA PAGINADA DEL HISTORIAL FILTRADO
// ============================================================
//
// Corresponde a:
//
// GET /dashboard/history/filter
//
// El backend devuelve:
//
// - Items:
//      registros de la página actual.
//
// - Total:
//      cantidad total de coincidencias.
//
// - Page:
//      página actual.
//
// - PageSize:
//      cantidad máxima por página.
//
// - TotalPages:
//      total de páginas disponibles.
//
// - UsuarioModeloIAId:
//      usuario biométrico filtrado.
//      null = todos.
//
// - Desde / Hasta:
//      rango de fechas locales de Ecuador.
//      null = todas las fechas.
//
// DateOnly es compatible con System.Text.Json
// en la versión .NET utilizada por este proyecto.
//

public class HistorialFiltroResponseDto
{
    public List<HistorialItemDto> Items { get; set; } =
        new();

    public int Total { get; set; }

    public int Page { get; set; } =
        1;

    public int PageSize { get; set; } =
        50;

    public int TotalPages { get; set; }

    public int? UsuarioModeloIAId { get; set; }

    public DateOnly? Desde { get; set; }

    public DateOnly? Hasta { get; set; }
}
