using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Api.Dtos;

namespace SistemasDenuncias.Tests;

/// <summary>
/// Pruebas de integración HTTP de la API REST de denuncias (TAREA 5.2).
/// Cada prueba crea su propia fábrica (base SQLite en memoria aislada) y verifica
/// tanto el código de estado como el cuerpo de la respuesta (ProblemDetails / DTOs).
/// </summary>
public class DenunciasApiTests
{
    /// <summary>Crea una fábrica con la base en memoria y las cuentas semilla de prueba.</summary>
    private static async Task<CustomWebApplicationFactory> CrearFabricaAsync()
    {
        var factory = new CustomWebApplicationFactory();
        await factory.SeedAsync();
        return factory;
    }

    /// <summary>Cuerpo JSON base para crear una denuncia válida.</summary>
    private static object DenunciaValida(string categoria = "Bacheo") => new
    {
        categoria,
        descripcion = "Bache grande en la calle principal",
        direccion = "Calle Principal #10",
        referencia = "Frente al parque central",
        latitud = 13.7m,
        longitud = -89.1m,
        coordenadaAproximada = true
    };

    /// <summary>Crea una denuncia como el cliente indicado y devuelve su identificador.</summary>
    private static async Task<int> CrearDenunciaAsync(HttpClient cliente, string categoria = "Bacheo")
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/denuncias", DenunciaValida(categoria));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var creada = await respuesta.Content.ReadFromJsonAsync<DenunciaResponse>();
        Assert.NotNull(creada);
        return creada!.Id;
    }

    /// <summary>
    /// Comprueba que la respuesta sea ProblemDetails (application/problem+json) y lo devuelve.
    /// </summary>
    private static async Task<ProblemDetails> LeerProblemaAsync(HttpResponseMessage respuesta)
    {
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problema);
        return problema!;
    }

    [Fact]
    public async Task SinToken_Devuelve401ConProblemDetails()
    {
        using var factory = await CrearFabricaAsync();
        using var cliente = factory.CreateClient();

        var respuesta = await cliente.GetAsync("/api/denuncias");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var problema = await LeerProblemaAsync(respuesta);
        Assert.Equal(401, problema.Status);
    }

    [Fact]
    public async Task CiudadanoCreaDenuncia_Devuelve201ConLocationYBody()
    {
        using var factory = await CrearFabricaAsync();
        using var cliente = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);

        var respuesta = await cliente.PostAsJsonAsync("/api/denuncias", DenunciaValida("Bacheo"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.NotNull(respuesta.Headers.Location);

        var creada = await respuesta.Content.ReadFromJsonAsync<DenunciaResponse>();
        Assert.NotNull(creada);
        Assert.True(creada!.Id > 0);
        Assert.Equal("Bacheo", creada.Categoria);
        Assert.Equal("Recibido", creada.Estado);
        Assert.Equal("Común", creada.Prioridad);
        Assert.StartsWith("SOY-", creada.Ticket);
        Assert.Contains(creada.Id.ToString(), respuesta.Headers.Location!.ToString());
    }

    [Fact]
    public async Task DatosInvalidos_Devuelve400ConProblemDetails()
    {
        using var factory = await CrearFabricaAsync();
        using var cliente = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);

        // Categoría vacía: falla la validación [Required] de DataAnnotations.
        var respuesta = await cliente.PostAsJsonAsync("/api/denuncias", new
        {
            categoria = "",
            descripcion = "Texto con longitud suficiente",
            direccion = "Calle con longitud suficiente"
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await LeerProblemaAsync(respuesta);
    }

    [Fact]
    public async Task CategoriaInexistente_Devuelve422ConProblemDetails()
    {
        using var factory = await CrearFabricaAsync();
        using var cliente = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);

        // Pasa las anotaciones pero no existe en CategoriasDenuncia.Todas: lo rechaza el servicio.
        var respuesta = await cliente.PostAsJsonAsync("/api/denuncias", new
        {
            categoria = "Categoria Inventada",
            descripcion = "Texto con longitud suficiente",
            direccion = "Calle con longitud suficiente"
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        var problema = await LeerProblemaAsync(respuesta);
        Assert.Equal(422, problema.Status);
    }

    [Fact]
    public async Task CiudadanoNoVeNiEditaDenunciaAjena_Devuelve404()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteB = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoB);
        var idDeB = await CrearDenunciaAsync(clienteB);

        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);

        var ver = await clienteA.GetAsync($"/api/denuncias/{idDeB}");
        Assert.Equal(HttpStatusCode.NotFound, ver.StatusCode);
        await LeerProblemaAsync(ver);

        var editar = await clienteA.PutAsJsonAsync($"/api/denuncias/{idDeB}", new
        {
            descripcion = "Intento de cambio por otro ciudadano",
            direccion = "Otra dirección"
        });
        Assert.Equal(HttpStatusCode.NotFound, editar.StatusCode);
        await LeerProblemaAsync(editar);
    }

    [Fact]
    public async Task CiudadanoNoPuedeCambiarEstadoNiEliminar_Devuelve403()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        var id = await CrearDenunciaAsync(clienteA);

        var patch = await clienteA.PatchAsJsonAsync($"/api/denuncias/{id}/estado", new { estado = "En proceso" });
        Assert.Equal(HttpStatusCode.Forbidden, patch.StatusCode);
        await LeerProblemaAsync(patch);

        var borrar = await clienteA.DeleteAsync($"/api/denuncias/{id}");
        Assert.Equal(HttpStatusCode.Forbidden, borrar.StatusCode);
        await LeerProblemaAsync(borrar);
    }

    [Fact]
    public async Task AdminAreaSoloVeYCambiaSuCategoria()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        var idBacheo = await CrearDenunciaAsync(clienteA, "Bacheo");
        var idDesechos = await CrearDenunciaAsync(clienteA, "Desechos sólidos");

        using var adminArea = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminArea);

        var lista = await adminArea.GetFromJsonAsync<ListaDenunciasResponse>("/api/denuncias");
        Assert.NotNull(lista);
        Assert.Equal(1, lista!.Total);
        Assert.All(lista.Items, item => Assert.Equal("Bacheo", item.Categoria));

        Assert.Equal(HttpStatusCode.OK, (await adminArea.GetAsync($"/api/denuncias/{idBacheo}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminArea.GetAsync($"/api/denuncias/{idDesechos}")).StatusCode);

        var patchAjeno = await adminArea.PatchAsJsonAsync(
            $"/api/denuncias/{idDesechos}/estado", new { estado = "En proceso" });
        Assert.Equal(HttpStatusCode.NotFound, patchAjeno.StatusCode);

        var patchPropio = await adminArea.PatchAsJsonAsync(
            $"/api/denuncias/{idBacheo}/estado", new { estado = "En proceso" });
        Assert.Equal(HttpStatusCode.OK, patchPropio.StatusCode);
    }

    [Fact]
    public async Task AdminGeneralVeTodasLasDenuncias()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        await CrearDenunciaAsync(clienteA, "Bacheo");
        await CrearDenunciaAsync(clienteA, "Desechos sólidos");

        using var adminGeneral = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminGeneral);
        var lista = await adminGeneral.GetFromJsonAsync<ListaDenunciasResponse>("/api/denuncias");

        Assert.NotNull(lista);
        Assert.Equal(2, lista!.Total);
    }

    [Fact]
    public async Task PutActualizaYGetDevuelveDatosActualizados()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        var id = await CrearDenunciaAsync(clienteA);

        var actualizar = await clienteA.PutAsJsonAsync($"/api/denuncias/{id}", new
        {
            descripcion = "Descripción actualizada por el dueño",
            direccion = "Nueva dirección 123",
            referencia = (string?)null,
            latitud = 13.69m,
            longitud = -89.19m,
            coordenadaAproximada = false
        });
        Assert.Equal(HttpStatusCode.OK, actualizar.StatusCode);

        var detalle = await clienteA.GetFromJsonAsync<DenunciaResponse>($"/api/denuncias/{id}");
        Assert.NotNull(detalle);
        Assert.Equal("Descripción actualizada por el dueño", detalle!.Descripcion);
        Assert.Equal("Nueva dirección 123", detalle.Direccion);
        Assert.False(detalle.CoordenadaAproximada);
    }

    [Fact]
    public async Task PatchEstadoGuardaHistorial()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        var id = await CrearDenunciaAsync(clienteA, "Bacheo");

        using var adminGeneral = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminGeneral);
        var patch = await adminGeneral.PatchAsJsonAsync($"/api/denuncias/{id}/estado", new { estado = "En proceso" });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var detalle = await adminGeneral.GetFromJsonAsync<DenunciaResponse>($"/api/denuncias/{id}");
        Assert.NotNull(detalle);
        Assert.Equal("En proceso", detalle!.Estado);
        Assert.Contains(detalle.Historial,
            h => h.EstadoAnterior == "Recibido" && h.EstadoNuevo == "En proceso");
    }

    [Fact]
    public async Task DeleteDevuelve204YLuegoGetDevuelve404()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);
        var id = await CrearDenunciaAsync(clienteA);

        using var adminGeneral = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminGeneral);

        var eliminar = await adminGeneral.DeleteAsync($"/api/denuncias/{id}");
        Assert.Equal(HttpStatusCode.NoContent, eliminar.StatusCode);

        var consultar = await adminGeneral.GetAsync($"/api/denuncias/{id}");
        Assert.Equal(HttpStatusCode.NotFound, consultar.StatusCode);
    }

    [Fact]
    public async Task IdInexistente_Devuelve404()
    {
        using var factory = await CrearFabricaAsync();
        using var clienteA = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiCiudadanoA);

        var respuesta = await clienteA.GetAsync("/api/denuncias/999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        var problema = await LeerProblemaAsync(respuesta);
        Assert.Equal(404, problema.Status);
    }
}
