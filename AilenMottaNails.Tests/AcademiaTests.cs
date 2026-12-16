using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace AilenMottaNails.Tests;

public class AcademiaTests : IDisposable
{
    readonly string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
    readonly string activation = Guid.NewGuid().ToString("N");
    readonly WebApplicationFactory<Program> web;
    readonly HttpClient client;

    public AcademiaTests()
    {
        web = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                    ["ConnectionStrings:Local"] = $"Data Source={file};Pooling=False",
                    ["ConnectionStrings:Academia"] = "",
                    ["ADMIN_PASSWORD"] = activation,
                    ["MP_ACCESS_TOKEN"] = "", ["MP_WEBHOOK_SECRET"] = ""
                }));
        });
        client = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    async Task<string> Token()
    {
        var html = await client.GetStringAsync("/");
        var token = Regex.Match(html, "name=\"csrf\" content=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        return html;
    }

    async Task Alta()
    {
        await Token();
        var registro = await client.PostAsJsonAsync("/api/cuenta/registro", new {
            nombre = "Alumna Prueba", email = "prueba@example.org", clave = Guid.NewGuid().ToString("N")
        });
        registro.EnsureSuccessStatusCode();
        Assert.Contains("httponly", string.Join("",registro.Headers.GetValues("Set-Cookie")).ToLowerInvariant());
        Assert.Contains("Mis cursos", await Token());
    }

    [Fact]
    public async Task Alumna_no_administra_y_no_puede_adelantar_el_video()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/mis-cursos")).StatusCode);
        await Alta();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/administracion/curso/0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/inscripciones/2", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/aula/1")).StatusCode);
        (await client.PostAsJsonAsync("/api/inscripciones/1", new { })).EnsureSuccessStatusCode();
        Assert.Contains("La t", await client.GetStringAsync("/aula/1"));
        var avance = new { cursoId = 1, leccionId = 1, segundos = 18 };
        (await client.PostAsJsonAsync("/api/aula/progreso", avance)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/aula/completar", avance)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/certificado/1")).StatusCode);
        Assert.Contains("Manicura rusa desde cero", await client.GetStringAsync("/mis-cursos"));
        (await client.PostAsJsonAsync("/api/cuenta/salir", new { })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/aula/1")).StatusCode);
    }

    [Fact]
    public async Task Administradora_publica_curso_y_emite_certificado()
    {
        await Alta();
        (await client.PostAsJsonAsync("/api/cuenta/activar", new { clave = activation })).EnsureSuccessStatusCode();
        await Token();
        Assert.Contains("Mi academia", await client.GetStringAsync("/administracion"));
        Assert.Contains("Nuevo curso", await client.GetStringAsync("/administracion/curso/0"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/cuenta/activar", new { clave = activation })).StatusCode);
        var curso = new {
            id = 0, version = Guid.NewGuid(), titulo = "Nuevo taller", descripcion = "Prueba del aula",
            imagen = "/gel.webp", precio = 0, nivel = "Inicial", publicado = true,
            lecciones = new[] { new { titulo = "Introducción", texto = "Ejercicio de clase", duracion = 0 } }
        };
        var crear = await client.PostAsJsonAsync("/api/admin/curso", curso);
        crear.EnsureSuccessStatusCode();
        var id = (await crear.Content.ReadFromJsonAsync<Dictionary<string,int>>())!["id"];
        Assert.Contains("Nuevo taller", await Token());
        (await client.PostAsJsonAsync($"/api/inscripciones/{id}",new { })).EnsureSuccessStatusCode();
        var aula = await client.GetStringAsync($"/aula/{id}");
        var clase = int.Parse(Regex.Match(aula, "data-leccion=\"(\\d+)\"").Groups[1].Value);
        (await client.PostAsJsonAsync("/api/aula/completar",new { cursoId=id, leccionId=clase })).EnsureSuccessStatusCode();
        Assert.Contains("Alumna Prueba",await client.GetStringAsync($"/certificado/{id}"));
    }

    [Fact]
    public async Task Recuperacion_no_revela_si_el_correo_existe()
    {
        await Token();
        var respuesta = await client.PostAsJsonAsync("/api/cuenta/olvide", new { email = "nadie@example.org" });
        respuesta.EnsureSuccessStatusCode();
        Assert.Contains("Si hay una cuenta", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rechaza_escrituras_sin_antifalsificacion_o_desde_otro_sitio()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/cuenta/registro",new { })).StatusCode);
        await Token();
        client.DefaultRequestHeaders.Add("Sec-Fetch-Site","cross-site");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/cuenta/registro",new { })).StatusCode);
    }

    public void Dispose()
    {
        client.Dispose();
        web.Dispose();
        File.Delete(file);
    }
}
