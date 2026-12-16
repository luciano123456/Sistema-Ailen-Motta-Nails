using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AilenMottaNails.Application.Controllers;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AilenMottaNails.Tests;

public sealed class PagosTests : IDisposable
{
    private const string Sitio = "https://academia.example";
    private const string Checkout = "https://www.mercadopago.com.ar/checkout/v1/redirect?pref_id=123-456";
    private const string Secreto = "clave-de-prueba";
    private readonly SqliteConnection conexion = new("Data Source=:memory:");
    private readonly AcademiaDb db;
    private readonly Proveedor proveedor = new();
    private readonly IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();

    public PagosTests()
    {
        conexion.Open();
        db = new AcademiaDb(new DbContextOptionsBuilder<AcademiaDb>().UseSqlite(conexion).Options);
        db.Database.EnsureCreated();
        db.AddRange(new Ajustes { Url = Sitio + "/" }, new Usuario { Id = 7 },
            new Curso { Id = 2, Titulo = "Esmaltado", Precio = 25000, Publicado = true });
        db.SaveChanges();
        config["MP_ACCESS_TOKEN"] = "APP_USR-prueba";
        config["MP_WEBHOOK_SECRET"] = Secreto;
    }

    private PagosController Api(string usuario = "7")
    {
        db.ChangeTracker.Clear();
        var contexto = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, usuario)], "jwt"))
        };
        return new PagosController(db, proveedor, config, new AvisosNulos()) { ControllerContext = new() { HttpContext = contexto } };
    }

    private sealed class Proveedor : HttpMessageHandler, IHttpClientFactory
    {
        public List<Uri> Consultas { get; } = [];
        public JsonElement Solicitud { get; private set; }
        public object Respuesta { get; set; } = new { id = "123-456", init_point = Checkout };
        public HttpStatusCode Codigo { get; set; } = HttpStatusCode.OK;
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("Bearer APP_USR-prueba", request.Headers.Authorization?.ToString());
            Consultas.Add(request.RequestUri!);
            if (request.Method == HttpMethod.Post)
            {
                Solicitud = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
                Assert.Equal(Solicitud.GetProperty("external_reference").GetString(),
                    request.Headers.GetValues("X-Idempotency-Key").Single());
            }
            else Assert.Equal(HttpMethod.Get, request.Method);
            return new HttpResponseMessage(Codigo) { Content = JsonContent.Create(Respuesta) };
        }
    }

    private async Task<Pago> Comprar()
    {
        var resultado = Assert.IsType<OkObjectResult>(await Api().Comprar(new(2), default));
        Assert.Equal(Checkout, JsonSerializer.SerializeToElement(resultado.Value).GetProperty("url").GetString());
        return db.Pagos.AsNoTracking().Single();
    }

    private void Cobro(Pago pago, string estado, int minuto = 0, long id = 901, decimal importe = 25000,
        string moneda = "ARS", decimal devuelto = 0, bool productivo = true)
    {
        proveedor.Respuesta = new
        {
            id, external_reference = pago.Referencia, currency_id = moneda, transaction_amount = importe,
            transaction_amount_refunded = devuelto, status = estado, live_mode = productivo,
            date_last_updated = new DateTimeOffset(2026, 6, 1, 12, minuto, 0, TimeSpan.FromHours(-3))
        };
    }

    private static string Firmar(long ts)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secreto));
        var firma = hmac.ComputeHash(Encoding.UTF8.GetBytes($"id:901;request-id:abc;ts:{ts};"));
        return $"v1={Convert.ToHexStringLower(firma)}, ts={ts}";
    }

    private Task<IActionResult> Webhook(string id = "901")
    {
        var api = Api();
        api.Request.QueryString = new QueryString($"?type=payment&data.id={id}");
        api.Request.Headers["x-request-id"] = "abc";
        api.Request.Headers["x-signature"] = Firmar(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        return api.Webhook(default);
    }

    [Fact]
    public void FirmaExigeIdRequestTiempoYMacValidos()
    {
        var ahora = DateTimeOffset.UtcNow;
        var ts = ahora.ToUnixTimeSeconds();
        var firma = Firmar(ts);
        Assert.True(MercadoPago.FirmaValida("901", "abc", firma, Secreto, ahora));
        Assert.True(MercadoPago.FirmaValida("901", "abc", Firmar(ahora.ToUnixTimeMilliseconds()), Secreto, ahora));
        Assert.False(MercadoPago.FirmaValida("901", "xyz", firma, Secreto, ahora));
        Assert.False(MercadoPago.FirmaValida("901", "abc", firma, "otra-clave", ahora));
        Assert.False(MercadoPago.FirmaValida("901", "abc", firma + $",ts={ts}", Secreto, ahora));
        Assert.False(MercadoPago.FirmaValida("901", "abc", Firmar(ts - 301), Secreto, ahora));
        Assert.False(MercadoPago.FirmaValida("901", "abc", Firmar(ts + 301), Secreto, ahora));
        Assert.False(MercadoPago.FirmaValida("901", "abc", $"ts={ts},v1={new string('z', 64)}", Secreto, ahora));
    }

    [Fact]
    public async Task NoConsultaIdsManipulados()
    {
        Assert.IsType<UnauthorizedObjectResult>(await Webhook("902"));
        Assert.IsType<BadRequestObjectResult>(await Api().Verificar(new("../901"), default));
        Assert.Empty(proveedor.Consultas);
    }

    [Theory]
    [InlineData("MP_WEBHOOK_SECRET")]
    [InlineData("MP_ACCESS_TOKEN")]
    [InlineData("url")]
    [InlineData("muestra")]
    [InlineData("oculto")]
    [InlineData("sin-precio")]
    [InlineData("inscripta")]
    public async Task NoIniciaComprasInvalidas(string caso)
    {
        var curso = db.Cursos.Single();
        switch (caso)
        {
            case "muestra": curso.Muestra = true; break;
            case "oculto": curso.Publicado = false; break;
            case "sin-precio": curso.Precio = 0; break;
            case "inscripta": db.Inscripciones.Add(new Inscripcion { UsuarioId = 7, CursoId = 2 }); break;
            case "url": db.Ajustes.Single().Url = "http://academia.example"; break;
            default: config[caso] = ""; break;
        }
        await db.SaveChangesAsync();
        var error = Assert.IsAssignableFrom<ObjectResult>(await Api().Comprar(new(2), default));
        Assert.True(error.StatusCode >= 400);
        Assert.True(JsonSerializer.SerializeToElement(error.Value).TryGetProperty("error", out _));
        Assert.Empty(proveedor.Consultas);
        Assert.Empty(db.Pagos);
    }

    [Fact]
    public async Task PreferenciaUsaPrecioDelCursoYRetornoConfiguradoSinDarAcceso()
    {
        var pago = await Comprar();
        Assert.Equal("https://api.mercadopago.com/checkout/preferences", proveedor.Consultas.Single().AbsoluteUri);
        var datos = proveedor.Solicitud;
        var item = datos.GetProperty("items")[0];
        Assert.Equal("ARS", item.GetProperty("currency_id").GetString());
        Assert.Equal(25000, item.GetProperty("unit_price").GetInt32());
        Assert.Equal(1, item.GetProperty("quantity").GetInt32());
        Assert.Equal(pago.Referencia, datos.GetProperty("external_reference").GetString());
        Assert.Equal("123-456", pago.PreferenciaId);
        Assert.Equal(Sitio + "/mis-cursos", datos.GetProperty("back_urls").GetProperty("success").GetString());
        Assert.StartsWith(Sitio + "/api/pagos/webhook", datos.GetProperty("notification_url").GetString());
        Assert.Empty(db.Inscripciones);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.OK)]
    public async Task FallaDelProveedorOUrlAjenaQuedaRegistradaSinEntregarAcceso(HttpStatusCode codigo)
    {
        proveedor.Codigo = codigo;
        proveedor.Respuesta = new { id = "123-456", init_point = "https://www.mercadopago.com.ar.example/" };
        Assert.Equal(502, Assert.IsType<ObjectResult>(await Api().Comprar(new(2), default)).StatusCode);
        Assert.Equal("error_preferencia", db.Pagos.Single().Estado);
        Assert.Equal(2, db.Registros.Count());
        Assert.Empty(db.Inscripciones);
    }

    [Fact]
    public async Task NoAceptaCobrosAjenosNiConDatosIncompatibles()
    {
        var pago = await Comprar();
        Cobro(pago, "approved");
        Assert.IsType<NotFoundObjectResult>(await Api("8").Verificar(new("901"), default));
        Cobro(pago, "approved", importe: 24999.99m);
        await Webhook();
        Cobro(pago, "approved", moneda: "USD");
        await Webhook();
        Cobro(pago, "approved", id: 902);
        await Webhook();
        Cobro(pago, "approved", productivo: false);
        await Webhook();
        Cobro(new Pago(), "approved");
        await Webhook();
        Assert.Empty(db.Inscripciones);
        Assert.Null(db.Pagos.Single().PagoId);
        Assert.Equal(2, db.Registros.Count());
    }

    [Theory]
    [InlineData("refunded", 0)]
    [InlineData("charged_back", 0)]
    [InlineData("approved", 1)]
    public async Task RetornoYWebhookSonIdempotentesYRevocanAcceso(string estado, int devuelto)
    {
        var pago = await Comprar();
        Cobro(pago, "pending");
        Assert.IsType<OkObjectResult>(await Webhook());
        Assert.Empty(db.Inscripciones);
        db.Cursos.Single().Precio = 30000;
        await db.SaveChangesAsync();
        Cobro(pago, "approved", 1);
        Assert.IsType<OkObjectResult>(await Api().Verificar(new("901"), default));
        Assert.Equal("https://api.mercadopago.com/v1/payments/901", proveedor.Consultas.Last().AbsoluteUri);
        await Webhook();
        Cobro(pago, "pending");
        await Webhook();
        Assert.True(db.Inscripciones.Single().Activa);
        Assert.Equal(4, db.Registros.Count());
        Cobro(pago, estado, 2, devuelto: devuelto);
        await Webhook();
        await Webhook();
        Cobro(pago, "approved", 1);
        await Api().Verificar(new("901"), default);
        Assert.False(db.Inscripciones.Single().Activa);
        Assert.Equal(devuelto > 0 ? "partially_refunded" : estado, db.Pagos.Single().Estado);
        Assert.Equal(5, db.Registros.Count());
    }

    [Fact]
    public async Task UnIdDePagoNoSePuedeAsignarAOtraCompra()
    {
        var pago = await Comprar();
        var otra = new Pago { CursoId = 2, UsuarioId = 7, Importe = 25000, PreferenciaId = "123-789" };
        db.Pagos.Add(otra);
        await db.SaveChangesAsync();
        Cobro(pago, "pending");
        await Webhook();
        Cobro(otra, "approved", 1);
        Assert.IsType<NotFoundObjectResult>(await Api().Verificar(new("901"), default));
        Assert.Equal("pending", db.Pagos.Single(p => p.PagoId == "901").Estado);
        Assert.Empty(db.Inscripciones);
    }

    [Fact]
    public async Task ReintentosDeUnaPreferenciaNoPisanOtrosCobros()
    {
        var pago = await Comprar();
        Cobro(pago, "rejected");
        await Webhook();
        Assert.Empty(db.Inscripciones);
        Cobro(pago, "approved", id: 902);
        await Api().Verificar(new("902"), default);
        await Api().Verificar(new("902"), default);
        Assert.True(db.Inscripciones.Single().Activa);
        Assert.Equal(2, db.Pagos.Count());
        Cobro(pago, "approved", id: 903);
        await Api().Verificar(new("903"), default);
        Cobro(pago, "refunded", 1, 902);
        await Api().Verificar(new("902"), default);
        Assert.True(db.Inscripciones.Single().Activa);
        Cobro(pago, "refunded", 1, 903);
        await Api().Verificar(new("903"), default);
        Assert.False(db.Inscripciones.Single().Activa);
        Assert.Equal(3, db.Pagos.Count());
    }

    private sealed class AvisosNulos : IAvisos
    {
        public Task CompraAsync(int usuarioId, int cursoId, string estado, int importe, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    public void Dispose()
    {
        proveedor.Dispose();
        db.Dispose();
        conexion.Dispose();
    }
}
