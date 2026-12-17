using System.Security.Claims;
using System.Threading.RateLimiting;
using AilenMottaNails.Application.Configuration;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration
    .AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.local.json", optional: true, reloadOnChange: true);
var services = builder.Services;
services.AddDbContext<AcademiaDb>((sp, options) =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    if (config.GetConnectionString("Academia") is { Length: > 0 } sql)
        options.UseSqlServer(sql);
    else if (builder.Environment.IsDevelopment())
        options.UseSqlite(config.GetConnectionString("Local") ?? "Data Source=academia.db");
    else throw new InvalidOperationException("Configurá ConnectionStrings__Academia para SQL Server.");
});
services.AddScoped<SitioLectura>();
services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<CargarSitio>();
});
services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
services.AddResponseCompression(o => o.EnableForHttps = true);
services.AddHttpClient();
services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
services.Configure<CorreoOpciones>(builder.Configuration.GetSection(CorreoOpciones.Seccion));
services.AddScoped<ICorreoSalida, CorreoSalida>();
services.AddScoped<IAvisos, Avisos>();
services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220000);
services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("cuenta", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
});

var validation = new TokenValidationParameters {
    ValidateIssuerSigningKey = true, ValidateLifetime = true, ValidateAudience = true, ValidateIssuer = true,
    ValidAlgorithms = [SecurityAlgorithms.HmacSha512], ValidIssuer = "AilenMottaNails",
    ValidAudience = "Academia", ClockSkew = TimeSpan.FromSeconds(10)
};
services.AddSingleton(validation);
services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = validation;
    options.MapInboundClaims = false;
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            ctx.Token = ctx.Request.Cookies["am.aula"];
            if (string.IsNullOrEmpty(ctx.Token)) ctx.NoResult();
            return Task.CompletedTask;
        },
        OnTokenValidated = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AcademiaDb>();
            var principal = ctx.Principal!;
            if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
                !Guid.TryParse(principal.FindFirstValue("sesion"), out var sid) ||
                !await db.Usuarios.AnyAsync(x => x.Id == id && x.Sesion == sid && x.Rol == principal.FindFirstValue(ClaimTypes.Role)))
                ctx.Fail("Sesión vencida");
        },
        OnChallenge = ctx =>
        {
            if (HttpMethods.IsGet(ctx.Request.Method) && !ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.HandleResponse();
                ctx.Response.Redirect("/?acceso=ingresar&volver=" + Uri.EscapeDataString(ctx.Request.Path + ctx.Request.QueryString));
            }
            return Task.CompletedTask;
        }
    };
});
var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AcademiaDb>();
    if (db.Database.IsSqlite()) await db.Database.EnsureCreatedAsync();
    await AdministradorInicial.Columnas(db);
    await AdministradorInicial.TablasSitio(db);
    await Catalogo.Inicializar(db);
    await SitioPublico.Asegurar(db);
    await AdministradorInicial.Asegurar(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>(),
        scope.ServiceProvider.GetRequiredService<IConfiguration>());
    validation.IssuerSigningKey = new SymmetricSecurityKey(await db.Ajustes.Select(a => a.Llave).SingleAsync());
}
var correoListo = app.Configuration.GetSection(CorreoOpciones.Seccion).Get<CorreoOpciones>() ?? new CorreoOpciones();
if (!correoListo.Listo)
    app.Logger.LogWarning("El correo no está listo. Copiá Correo:Usuario y Correo:Clave de Punto Impulso a appsettings.local.json.");

app.UseExceptionHandler(handler => handler.Run(async ctx =>
{
    var conflict = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error is DbUpdateConcurrencyException;
    ctx.Response.StatusCode = conflict ? 409 : 500;
    await ctx.Response.WriteAsJsonAsync(new { error = conflict ? "El registro cambió. Recargá e intentá de nuevo." : "No pudimos completar la operación." });
}));
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseResponseCompression();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' https: data:; media-src 'self' https:; frame-ancestors 'self'; object-src 'none'; base-uri 'self'; form-action 'self'";
    var site = ctx.Request.Headers["Sec-Fetch-Site"].ToString();
    if (ctx.Request.Method is not ("GET" or "HEAD" or "OPTIONS") && site is not ("" or "same-origin" or "none"))
    {
        ctx.Response.StatusCode = 403;
        return;
    }
    await next();
});
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = ctx =>
    ctx.Context.Response.Headers.CacheControl = "public,max-age=86400" });
app.Use(async (ctx, next) => { ctx.Response.Headers.CacheControl = "no-store"; await next(); });
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program;
