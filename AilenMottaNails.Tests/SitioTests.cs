using System.Net;
using System.Net.Http.Json;
using System.Web;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace AilenMottaNails.Tests;

public class SitioTests : IDisposable
{
    readonly string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");
    readonly string activation = Guid.NewGuid().ToString("N");
    WebApplicationFactory<Program>? web;
    HttpClient? client;

    HttpClient Abrir()
    {
        client?.Dispose();
        web?.Dispose();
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
        return client;
    }

    async Task<string> Token()
    {
        var html = await client!.GetStringAsync("/");
        var token = Regex.Match(html, "name=\"csrf\" content=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        return html;
    }

    public void Dispose()
    {
        client?.Dispose();
        web?.Dispose();
        File.Delete(file);
    }

    [Fact]
    public async Task Alumna_no_guarda_la_pantalla_y_la_administradora_cambia_la_portada()
    {
        Abrir();
        var inicio = await Token();
        Assert.Contains("Dominá el arte de la", WebUtility.HtmlDecode(inicio));
        Assert.Contains("¿Qué es la manicura rusa?", WebUtility.HtmlDecode(inicio));
        Assert.Contains("<em>manicura rusa</em>", inicio);

        var alta = await client.PostAsJsonAsync("/api/cuenta/registro", new {
            nombre = "Alumna Prueba", email = "sitio@example.org", clave = Guid.NewGuid().ToString("N")
        });
        alta.EnsureSuccessStatusCode();
        await Token();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/administracion/sitio")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/admin/sitio", new { portadaTitulo = "No" })).StatusCode);
        Assert.Contains("Dominá el arte de la", WebUtility.HtmlDecode(await client.GetStringAsync("/")));

        (await client.PostAsJsonAsync("/api/cuenta/activar", new { clave = activation })).EnsureSuccessStatusCode();
        await Token();
        var editor = await client.GetStringAsync("/administracion/sitio");
        Assert.Contains("Pantalla del sitio", editor);
        var token = Regex.Match(editor, "name=\"csrf\" content=\"([^\"]+)\"").Groups[1].Value;
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        var json = Regex.Match(editor, "<script id=\"sitio-datos\" type=\"application/json\">(?<c>.*?)</script>", RegexOptions.Singleline).Groups["c"].Value;
        Assert.NotEmpty(json);
        var doc = JsonNode.Parse(json)!.AsObject();
        doc["portadaImagen"] = "/no-existe.webp";
        var invalida = await client.PostAsync("/api/admin/sitio", new StringContent(doc.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        Assert.Contains("Dominá el arte de la", WebUtility.HtmlDecode(await client.GetStringAsync("/")));

        doc["portadaImagen"] = "/manicura.webp";
        doc["portadaTitulo"] = "Portada de prueba *unica*";
        doc["preguntas"] = JsonNode.Parse("""[{"pregunta":"¿Pregunta de prueba?","respuesta":"Respuesta <b>segura</b>","visible":true}]""");
        var guarda = await client.PostAsync("/api/admin/sitio", new StringContent(doc.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.True(guarda.IsSuccessStatusCode, await guarda.Content.ReadAsStringAsync());
        var despues = await client.GetStringAsync("/");
        var visible = WebUtility.HtmlDecode(despues);
        Assert.Contains("Portada de prueba", visible);
        Assert.Contains("<em>unica</em>", despues);
        Assert.DoesNotContain("Dominá el arte de la", visible);
        Assert.Contains("¿Pregunta de prueba?", visible);
        Assert.Contains("Respuesta &lt;b&gt;segura&lt;/b&gt;", despues);
        Assert.DoesNotContain("<b>segura</b>", despues);
        Assert.DoesNotContain("¿Qué es la manicura rusa?", visible);
    }

    [Fact]
    public async Task Una_base_vieja_crea_el_sitio_sin_perder_los_cursos()
    {
        Abrir();
        Assert.Contains("Manicura rusa desde cero", await Token());
        client!.Dispose();
        web!.Dispose();
        client = null;
        web = null;
        await using (var conn = new SqliteConnection($"Data Source={file};Pooling=False"))
        {
            await conn.OpenAsync();
            foreach (var tabla in new[] { "PreguntasSitio", "VentajasSitio", "Sitios" })
            {
                var cmd = conn.CreateCommand();
                cmd.CommandText = $"DROP TABLE IF EXISTS {tabla}";
                await cmd.ExecuteNonQueryAsync();
            }
        }
        Abrir();
        var otra = await Token();
        Assert.Contains("Dominá el arte de la", WebUtility.HtmlDecode(otra));
        Assert.Contains("Manicura rusa desde cero", otra);
        Assert.Contains("¿Qué es la manicura rusa?", WebUtility.HtmlDecode(otra));
    }
}
