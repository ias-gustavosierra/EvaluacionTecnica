using System.Net;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NaturalAndina.Api.Infrastructure;

namespace Api.Tests;

public sealed class DbFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; } = new();
    public async Task InitializeAsync() => await Factory.InicializarAsync();
    public Task DisposeAsync() { Factory.Dispose(); return Task.CompletedTask; }
}

public class PedidosApiTests(DbFixture fx) : IClassFixture<DbFixture>, IAsyncLifetime
{
    private ApiFactory F => fx.Factory;
    public Task InitializeAsync() => F.ReiniciarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private const string Url = "/campanas/2027-03/pedidos";
    private static object Cuerpo(object[] lineas, string dir = "Cra 50 # 45-12, Bello", string cel = "3004182296")
        => new { lineas, direccionEntrega = dir, celularContacto = cel };
    private static object L(string codigo, int cantidad) => new { codigo, cantidad };

    private static async Task<(HttpStatusCode, JsonElement)> Post(HttpClient c, object body, string? clave = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Url) { Content = JsonContent.Create(body) };
        if (clave is not null) req.Headers.Add("Idempotency-Key", clave);
        var r = await c.SendAsync(req);
        var txt = await r.Content.ReadAsStringAsync();
        return (r.StatusCode, JsonDocument.Parse(txt).RootElement.Clone());
    }

    private static readonly object[] Pedido1 = [L("20533", 1), L("31187", 2), L("90001", 1)];
    private static readonly object[] Pedido2 = [L("20417", 3), L("90014", 2)];
    private static readonly object[] Pedido3 = [L("20533", 6), L("40220", 4), L("31102", 2), L("40356", 1)];
    private static readonly object[] Pedido4 = [L("20533", 2)];
    private static readonly object[] Pedido5 = [L("20417", 4)];

    [Fact]
    public async Task Pedido1_201_con_valores_y_cupo_actualizado()
    {
        var (s, j) = await Post(F.ClienteDe("A-118230"), Cuerpo(Pedido1));
        Assert.Equal(HttpStatusCode.Created, s);
        Assert.Equal(209_700, j.GetProperty("valorCatalogo").GetInt64());
        Assert.Equal(32_475, j.GetProperty("ganancia").GetInt64());
        Assert.Equal(6_500, j.GetProperty("ayudasVentas").GetInt64());
        Assert.Equal(183_725, j.GetProperty("valorAPagar").GetInt64());
        Assert.Equal(266_275, j.GetProperty("cupoDisponible").GetInt64());
        Assert.StartsWith("P-", j.GetProperty("id").GetString());
        Assert.Equal("2027-03", j.GetProperty("campana").GetString());
    }

    [Fact]
    public async Task Pedido2_409_pedido_minimo()
    {
        var (s, j) = await Post(F.ClienteDe("A-120775"), Cuerpo(Pedido2, "Cl 30 # 70-41, Medellín", "3117025583"));
        Assert.Equal(HttpStatusCode.Conflict, s);
        Assert.Equal("PEDIDO_MINIMO", j.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Pedido3_201_escala_35()
    {
        var (s, j) = await Post(F.ClienteDe("A-097412"), Cuerpo(Pedido3));
        Assert.Equal(HttpStatusCode.Created, s);
        Assert.Equal(741_960, j.GetProperty("valorAPagar").GetInt64());
        Assert.Equal(458_040, j.GetProperty("cupoDisponible").GetInt64());
    }

    [Fact]
    public async Task Pedido4_409_cupo_insuficiente_y_no_descuenta_cupo()
    {
        var c = F.ClienteDe("A-120775");
        var (s, j) = await Post(c, Cuerpo(Pedido4));
        Assert.Equal(HttpStatusCode.Conflict, s);
        Assert.Equal("CUPO_INSUFICIENTE", j.GetProperty("codigo").GetString());
        var g = await c.GetFromJsonAsync<JsonElement>("/asesoras/A-120775");
        Assert.Equal(180_000, g.GetProperty("cupoDisponible").GetInt64());
        Assert.Equal(JsonValueKind.Null, g.GetProperty("pedidoCampanaActual").ValueKind);
    }

    [Fact]
    public async Task Pedido5_409_asesora_suspendida()
    {
        var (s, j) = await Post(F.ClienteDe("A-131006"), Cuerpo(Pedido5));
        Assert.Equal(HttpStatusCode.Conflict, s);
        Assert.Equal("ASESORA_SUSPENDIDA", j.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Campana_cerrada_409_y_antes_de_abrir_tambien()
    {
        F.Reloj.Ahora = new DateTimeOffset(2027, 3, 2, 0, 0, 0, TimeSpan.FromHours(-5));
        var (s, j) = await Post(F.ClienteDe("A-118230"), Cuerpo(Pedido1));
        Assert.Equal(HttpStatusCode.Conflict, s);
        Assert.Equal("CAMPANA_CERRADA", j.GetProperty("codigo").GetString());

        F.Reloj.Ahora = new DateTimeOffset(2027, 3, 1, 23, 59, 59, TimeSpan.FromHours(-5));
        var (s2, _) = await Post(F.ClienteDe("A-118230"), Cuerpo(Pedido1));
        Assert.Equal(HttpStatusCode.Created, s2); // el último segundo del 1 de marzo aún se recibe
    }

    [Fact]
    public async Task Validacion_422_con_campo_codigo_y_mensaje()
    {
        var lineas = new object[] { L("20533", 1), L("20533", 1), L("99999", 2), L("1234", 1), L("90001", 3), L("20417", 25),
            new { codigo = "31102", cantidad = 1.5 } };
        var (s, j) = await Post(F.ClienteDe("A-118230"), Cuerpo(lineas, "corta", "2004182296"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, s);
        var errores = j.GetProperty("errores").EnumerateArray()
            .ToDictionary(e => e.GetProperty("campo").GetString()!, e => e.GetProperty("codigo").GetString()!);
        Assert.Equal("DUPLICADO", errores["lineas[1].codigo"]);
        Assert.Equal("NO_EXISTE_EN_CATALOGO", errores["lineas[2].codigo"]);
        Assert.Equal("FORMATO", errores["lineas[3].codigo"]);
        Assert.Equal("MAXIMO_AYUDA_VENTAS", errores["lineas[4].cantidad"]);
        Assert.Equal("FUERA_DE_RANGO", errores["lineas[5].cantidad"]);
        Assert.Equal("ENTERO_REQUERIDO", errores["lineas[6].cantidad"]);
        Assert.Equal("LONGITUD", errores["direccionEntrega"]);
        Assert.Equal("FORMATO", errores["celularContacto"]);
    }

    [Fact]
    public async Task Validacion_422_lineas_vacias_y_mas_de_30()
    {
        var (s, j) = await Post(F.ClienteDe("A-118230"), Cuerpo([]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, s);
        Assert.Equal("lineas", j.GetProperty("errores")[0].GetProperty("campo").GetString());
        var treintaYUna = Enumerable.Range(0, 31).Select(_ => L("20533", 1)).ToArray();
        var (s2, _) = await Post(F.ClienteDe("A-118230"), Cuerpo(treintaYUna));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, s2);
    }

    [Fact]
    public async Task Sin_token_401_y_campana_inexistente_404()
    {
        var anon = F.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync(Url, Cuerpo(Pedido1))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/asesoras/A-118230")).StatusCode);
        var r = await F.ClienteDe("A-118230").PostAsJsonAsync("/campanas/2027-99/pedidos", Cuerpo(Pedido1));
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Get_asesora_propia_enmascara_documento_y_renueva_token_ajena_403_inexistente_403()
    {
        var c = F.ClienteDe("A-118230");
        var r = await c.GetAsync("/asesoras/A-118230");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.Contains("X-Token"));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("**.***.877", j.GetProperty("documento").GetString());
        Assert.Equal(450_000, j.GetProperty("cupoDisponible").GetInt64());
        Assert.Equal("Activa", j.GetProperty("estado").GetString());
        Assert.False(j.TryGetProperty("cupoAsignado", out _)); // solo lo necesario
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/asesoras/A-120775")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/asesoras/A-000000")).StatusCode);
    }

    [Fact]
    public async Task Get_inexistente_con_token_valido_404()
    {
        var c = F.ClienteDe("A-555555"); // token válido de una asesora que no existe
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/asesoras/A-555555")).StatusCode);
    }

    [Fact]
    public async Task Reintento_con_misma_clave_devuelve_el_mismo_pedido_y_descuenta_cupo_una_vez()
    {
        var c = F.ClienteDe("A-118230");
        var (s1, j1) = await Post(c, Cuerpo(Pedido1), "clave-1");
        var (s2, j2) = await Post(c, Cuerpo(Pedido1), "clave-1");
        Assert.Equal(HttpStatusCode.Created, s1);
        Assert.Equal(HttpStatusCode.Created, s2);
        Assert.Equal(j1.GetProperty("id").GetString(), j2.GetProperty("id").GetString());
        Assert.Equal(266_275, j2.GetProperty("cupoDisponible").GetInt64());
        var g = await c.GetFromJsonAsync<JsonElement>("/asesoras/A-118230");
        Assert.Equal(j1.GetProperty("id").GetString(), g.GetProperty("pedidoCampanaActual").GetString());
    }

    [Fact]
    public async Task Segundo_pedido_con_otra_clave_409_duplicado_sin_tocar_cupo()
    {
        var c = F.ClienteDe("A-118230");
        await Post(c, Cuerpo(Pedido1), "a");
        var (s, j) = await Post(c, Cuerpo(Pedido1), "b");
        Assert.Equal(HttpStatusCode.Conflict, s);
        Assert.Equal("PEDIDO_DUPLICADO", j.GetProperty("codigo").GetString());
        Assert.Equal(266_275, (await c.GetFromJsonAsync<JsonElement>("/asesoras/A-118230")).GetProperty("cupoDisponible").GetInt64());
    }

    [Fact] // El fallo de 2026-17: envíos simultáneos de la misma asesora
    public async Task Concurrencia_misma_asesora_claves_distintas_solo_un_pedido_y_cupo_una_vez()
    {
        var c = F.ClienteDe("A-118230");
        var res = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Post(c, Cuerpo(Pedido1), $"k{i}")));
        Assert.Equal(1, res.Count(r => r.Item1 == HttpStatusCode.Created));
        Assert.All(res.Where(r => r.Item1 != HttpStatusCode.Created),
            r => Assert.Equal("PEDIDO_DUPLICADO", r.Item2.GetProperty("codigo").GetString()));
        var (pedidos, utilizado) = await Estado("A-118230");
        Assert.Equal(1, pedidos);
        Assert.Equal(150_000 + 183_725, utilizado);
    }

    [Fact] // Reintentos automáticos del cliente web: misma clave en paralelo
    public async Task Concurrencia_misma_clave_todas_reciben_el_mismo_pedido()
    {
        var c = F.ClienteDe("A-097412");
        var res = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Post(c, Cuerpo(Pedido3), "misma")));
        Assert.All(res, r => Assert.Equal(HttpStatusCode.Created, r.Item1));
        Assert.Single(res.Select(r => r.Item2.GetProperty("id").GetString()).Distinct());
        var (pedidos, utilizado) = await Estado("A-097412");
        Assert.Equal(1, pedidos);
        Assert.Equal(300_000 + 741_960, utilizado);
    }

    [Fact]
    public async Task Logs_no_contienen_datos_personales()
    {
        lock (ProveedorLogsEnMemoria.Mensajes) ProveedorLogsEnMemoria.Mensajes.Clear();
        var c = F.ClienteDe("A-118230");
        await c.GetAsync("/asesoras/A-118230");
        await Post(c, Cuerpo(Pedido1, "Cra 50 # 45-12, Bello", "3004182296"), "x");
        await Post(c, Cuerpo(Pedido1, "corta", "123"), "y"); // 422
        string todo;
        lock (ProveedorLogsEnMemoria.Mensajes) todo = string.Join("\n", ProveedorLogsEnMemoria.Mensajes);
        Assert.NotEmpty(todo);
        foreach (var pii in new[] { "43.512.877", "512.877", "3004182296", "Cra 50", "Bello", "Luz Marina", "Restrepo" })
            Assert.DoesNotContain(pii, todo);
    }

    private async Task<(int pedidos, long utilizado)> Estado(string codigo)
    {
        using var scope = F.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Pedidos.CountAsync(p => p.AsesoraCodigo == codigo),
                await db.Asesoras.Where(a => a.Codigo == codigo).Select(a => a.CupoUtilizado).SingleAsync());
    }
}
