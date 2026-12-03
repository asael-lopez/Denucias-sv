using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SistemasDenuncias.Api.Dtos;

namespace SistemasDenuncias.Tests;

/// <summary>
/// Flujo funcional completo end-to-end por HTTP (TAREA 5.2):
/// login real -> crear denuncia -> consultar -> el administrador de área cambia
/// el estado -> el ciudadano ve el nuevo estado -> el administrador general elimina.
/// </summary>
public class ApiFuncionalTests
{
    [Fact]
    public async Task FlujoCompleto_LoginCrearConsultarCambiarEstadoEliminar()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.SeedAsync();

        // 1) El ciudadano inicia sesión por el endpoint real y obtiene su JWT.
        using var clienteAnonimo = factory.CreateClient();
        var tokenCiudadano = await CustomWebApplicationFactory.IniciarSesionAsync(
            clienteAnonimo,
            CustomWebApplicationFactory.DuiCiudadanoA,
            CustomWebApplicationFactory.PasswordPrueba);

        using var clienteCiudadano = factory.CreateClient();
        clienteCiudadano.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokenCiudadano);

        // 2) Crea una denuncia.
        var crear = await clienteCiudadano.PostAsJsonAsync("/api/denuncias", new
        {
            categoria = "Bacheo",
            descripcion = "Bache profundo frente a la escuela",
            direccion = "Avenida Central #45",
            latitud = 13.71m,
            longitud = -89.14m
        });
        Assert.Equal(HttpStatusCode.Created, crear.StatusCode);
        var creada = await crear.Content.ReadFromJsonAsync<DenunciaResponse>();
        Assert.NotNull(creada);
        Assert.Equal("Recibido", creada!.Estado);

        // 3) La consulta como ciudadano (solo puede ver las suyas).
        var detalle = await clienteCiudadano.GetFromJsonAsync<DenunciaResponse>($"/api/denuncias/{creada.Id}");
        Assert.NotNull(detalle);
        Assert.Equal(creada.Ticket, detalle!.Ticket);

        // 4) El administrador de área (categoría Bacheo) cambia el estado.
        using var clienteArea = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminArea);
        var cambiar = await clienteArea.PatchAsJsonAsync(
            $"/api/denuncias/{creada.Id}/estado",
            new { estado = "En proceso" });
        Assert.Equal(HttpStatusCode.OK, cambiar.StatusCode);

        // 5) El ciudadano ve el nuevo estado.
        var detalleActualizado = await clienteCiudadano.GetFromJsonAsync<DenunciaResponse>(
            $"/api/denuncias/{creada.Id}");
        Assert.NotNull(detalleActualizado);
        Assert.Equal("En proceso", detalleActualizado!.Estado);

        // 6) El administrador general elimina la denuncia.
        using var clienteGeneral = await factory.CrearClienteAutenticadoAsync(CustomWebApplicationFactory.DuiAdminGeneral);
        var eliminar = await clienteGeneral.DeleteAsync($"/api/denuncias/{creada.Id}");
        Assert.Equal(HttpStatusCode.NoContent, eliminar.StatusCode);

        var trasEliminar = await clienteGeneral.GetAsync($"/api/denuncias/{creada.Id}");
        Assert.Equal(HttpStatusCode.NotFound, trasEliminar.StatusCode);
    }
}
