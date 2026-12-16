using System.Security.Claims;
using System.Text.Json;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.Application.Controllers;

[ApiController]
[Authorize]
[ValidarEntradaPago(Order = -3000)]
[Route("api/pagos")]
public sealed class PagosController(AcademiaDb db, IHttpClientFactory clientes, IConfiguration config, IAvisos avisos) : ControllerBase
{
    public sealed record Compra(int CursoId);
    public sealed record Verificacion(string? PagoId);

    private int UsuarioId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost("comprar")]
    public async Task<IActionResult> Comprar([FromBody] Compra compra, CancellationToken ct)
    {
        var usuarioId = UsuarioId;
        var curso = await db.Cursos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == compra.CursoId, ct);
        if (curso is not { Publicado: true, Muestra: false, Precio: > 0 })
            return BadRequest(new { error = "Este curso no está disponible para comprar." });
        if (await db.Inscripciones.AnyAsync(i => i.UsuarioId == usuarioId && i.CursoId == curso.Id && i.Activa, ct))
            return Conflict(new { error = "Ya tenés acceso a este curso." });

        var ajustes = await db.Ajustes.SingleOrDefaultAsync(ct);
        if (!Uri.TryCreate(ajustes?.Url, UriKind.Absolute, out var sitio) || sitio.Scheme != Uri.UriSchemeHttps
            || !sitio.IsWellFormedOriginalString() || sitio.UserInfo != "" || sitio.Query != "" || sitio.Fragment != "")
            return SinConfiguracion();

        return await EjecutarAsync(async mp =>
        {
            var url = await mp.CrearPreferenciaAsync(curso, usuarioId, sitio.AbsoluteUri.TrimEnd('/'), ct);
            return Ok(new { url });
        }, ct);
    }

    [HttpPost("verificar")]
    public Task<IActionResult> Verificar([FromBody] Verificacion datos, CancellationToken ct) =>
        EjecutarAsync(async mp =>
        {
            if (!MercadoPago.IdValido(datos.PagoId))
                return BadRequest(new { error = "El identificador de pago no es válido." });
            var estado = await mp.SincronizarAsync(datos.PagoId, UsuarioId, ct);
            return estado == null
                ? NotFound(new { error = "No pudimos validar ese pago para tu cuenta." })
                : Ok(new { estado });
        }, ct);

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [HttpPost("webhook")]
    public Task<IActionResult> Webhook(CancellationToken ct) =>
        EjecutarAsync(async mp =>
        {
            // La firma cubre el ID de la URL, no el cuerpo del POST.
            var id = Request.Query["data.id"].ToString();
            if (!MercadoPago.FirmaValida(id, Request.Headers["x-request-id"].ToString(),
                Request.Headers["x-signature"].ToString(), config["MP_WEBHOOK_SECRET"]!, DateTimeOffset.UtcNow))
                return Unauthorized(new { error = "Firma de Mercado Pago inválida." });

            if (Request.Query["type"].ToString() is "" or "payment")
                await mp.SincronizarAsync(id, null, ct);
            return Ok(new { recibido = true });
        }, ct);

    private ObjectResult SinConfiguracion() =>
        StatusCode(503, new { error = "Los pagos no están configurados. Intentá más tarde." });

    private async Task<IActionResult> EjecutarAsync(Func<MercadoPago, Task<IActionResult>> operacion, CancellationToken ct)
    {
        var token = config["MP_ACCESS_TOKEN"];
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(config["MP_WEBHOOK_SECRET"]))
            return SinConfiguracion();

        using var cliente = clientes.CreateClient();
        cliente.Timeout = TimeSpan.FromSeconds(12);
        try
        {
            return await operacion(new MercadoPago(db, cliente, token, avisos));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException
            || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return StatusCode(502, new { error = "No pudimos comunicarnos con Mercado Pago. Volvé a intentar." });
        }
        catch (DbUpdateException)
        {
            return StatusCode(503, new { error = "No pudimos guardar el pago. Volvé a intentar." });
        }
    }
}

// Antes de ModelStateInvalidFilter de ApiController, para conservar el contrato { error }.
internal sealed class ValidarEntradaPagoAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid)
            context.Result = new BadRequestObjectResult(new { error = "Los datos del pago no son válidos." });
    }
}
