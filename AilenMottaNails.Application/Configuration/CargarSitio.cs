using AilenMottaNails.BLL.Service;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AilenMottaNails.Application.Configuration;

public class CargarSitio(SitioLectura sitio) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ViewResult && context.Controller is Controller controlador && controlador.ViewData["Sitio"] is not SitioDocumento)
            controlador.ViewData["Sitio"] = await sitio.Actual();
        await next();
    }
}
