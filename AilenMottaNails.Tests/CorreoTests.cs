using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AilenMottaNails.Tests;

public class CorreoTests : IDisposable
{
    readonly string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
    readonly WebApplicationFactory<Program> web;
    readonly HttpClient client;

    public CorreoTests()
    {
        CorreoPrueba.Bandeja.Clear();
        web = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                    ["ConnectionStrings:Local"] = $"Data Source={file};Pooling=False",
                    ["ConnectionStrings:Academia"] = "",
                    ["Administrador:Nombre"] = "Ailen Motta",
                    ["Administrador:Correo"] = "ailen@ejemplo.com",
                    ["Administrador:Clave"] = "clave-de-prueba-1",
                    ["MP_ACCESS_TOKEN"] = "", ["MP_WEBHOOK_SECRET"] = ""
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICorreoSalida>();
                services.AddScoped<ICorreoSalida, CorreoPrueba>();
            });
        });
        client = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [Fact]
    public async Task Registro_pide_codigo_y_la_misma_clave_abre_la_administracion()
    {
        await Token();
        var registro = await client.PostAsJsonAsync("/api/cuenta/registro", new {
            nombre = "Luz Pérez", email = "luz@ejemplo.com", clave = "clave-de-alumna"
        });
        registro.EnsureSuccessStatusCode();
        Assert.Contains("pendiente", await registro.Content.ReadAsStringAsync());
        var cookies = registro.Headers.TryGetValues("Set-Cookie", out var valores) ? string.Join(";", valores) : "";
        Assert.DoesNotContain("am.aula", cookies);
        var aviso = Assert.Single(CorreoPrueba.Bandeja, m => m.Destino == "academia@ejemplo.com" && m.Asunto.Contains("Nueva alumna"));
        Assert.Contains("luz@ejemplo.com", aviso.Texto);
        var codigo = Regex.Match(Assert.Single(CorreoPrueba.Bandeja, m => m.Destino == "luz@ejemplo.com").Texto, @"\d{6}").Value;
        Assert.Equal(6, codigo.Length);

        var confirmar = await client.PostAsJsonAsync("/api/cuenta/confirmar", new { email = "luz@ejemplo.com", codigo });
        confirmar.EnsureSuccessStatusCode();
        Assert.Contains("am.aula", string.Join(";", confirmar.Headers.GetValues("Set-Cookie")));
        Assert.Contains("data-session=\"yes\"", await client.GetStringAsync("/mis-cursos"));

        await Token();
        (await client.PostAsJsonAsync("/api/cuenta/salir", new { })).EnsureSuccessStatusCode();
        await Token();
        var ingreso = await client.PostAsJsonAsync("/api/cuenta/ingresar", new { email = "ailen@ejemplo.com", clave = "clave-de-prueba-1" });
        ingreso.EnsureSuccessStatusCode();
        Assert.Contains("Mi academia", await client.GetStringAsync("/administracion"));
    }

    [Fact]
    public async Task Compra_aprobada_avisa_a_la_alumna_y_al_buzon()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        await using var db = new AcademiaDb(new DbContextOptionsBuilder<AcademiaDb>().UseSqlite(conexion).Options);
        await db.Database.EnsureCreatedAsync();
        db.Usuarios.Add(new Usuario { Nombre = "Luz", Email = "luz@ejemplo.com", ClaveHash = "x" });
        db.Cursos.Add(new Curso { Titulo = "Nivelación con gel", Precio = 49500, Publicado = true });
        await db.SaveChangesAsync();
        var correo = new CorreoPrueba();
        var avisos = new Avisos(db, correo, NullLogger<Avisos>.Instance);
        await avisos.CompraAsync(1, 1, "approved", 49500);
        Assert.Contains(CorreoPrueba.Bandeja, m => m.Destino == "luz@ejemplo.com" && m.Texto.Contains("Nivelación con gel"));
        Assert.Contains(CorreoPrueba.Bandeja, m => m.Destino == "academia@ejemplo.com");
        var antes = CorreoPrueba.Bandeja.Count;
        await avisos.CompraAsync(1, 1, "pending", 49500);
        Assert.Equal(antes, CorreoPrueba.Bandeja.Count);
    }

    async Task Token()
    {
        var html = await client.GetStringAsync("/");
        var token = Regex.Match(html, "name=\"csrf\" content=\"([^\"]+)\"").Groups[1].Value;
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
    }

    public void Dispose()
    {
        client.Dispose();
        web.Dispose();
        CorreoPrueba.Bandeja.Clear();
        File.Delete(file);
    }

    sealed class CorreoPrueba : ICorreoSalida
    {
        public static List<(string Destino, string Asunto, string Texto)> Bandeja { get; } = [];
        public bool Listo => true;
        public string Buzon => "academia@ejemplo.com";
        public Task EnviarAsync(string destino, string asunto, string texto, CancellationToken ct = default)
        {
            Bandeja.Add((destino, asunto, texto));
            return Task.CompletedTask;
        }
    }
}
