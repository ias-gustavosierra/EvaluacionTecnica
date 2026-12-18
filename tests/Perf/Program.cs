// Carga del endpoint más exigido (POST /campanas/{c}/pedidos) con asesoras sintéticas S-000001...
// Uso: dotnet run -c Release -- <baseUrl> <total> <concurrencia> [primeraAsesora=1] [campana=2027-03]
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

var baseUrl = args.ElementAtOrDefault(0) ?? "http://localhost:5080";
var total = int.Parse(args.ElementAtOrDefault(1) ?? "20000");
var conc = int.Parse(args.ElementAtOrDefault(2) ?? "64");
var primera = int.Parse(args.ElementAtOrDefault(3) ?? "1");
var campana = args.ElementAtOrDefault(4) ?? "2027-03";
var clave = Environment.GetEnvironmentVariable("JWT_CLAVE") ?? "clave-de-pruebas-solo-desarrollo-32-bytes-minimo!!";
var emisor = "natural-andina-pruebas";
var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)), SecurityAlgorithms.HmacSha256);
var jwt = new JwtSecurityTokenHandler();

string Token(string cod) => jwt.WriteToken(new JwtSecurityToken(emisor, emisor, [new Claim("codigo", cod)],
    expires: DateTime.UtcNow.AddMinutes(30), signingCredentials: creds));

using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = conc }) { BaseAddress = new Uri(baseUrl) };
var body = new { lineas = new[] { new { codigo = "20533", cantidad = 2 } }, direccionEntrega = "Calle sintetica 123", celularContacto = "3000000000" };
var latencias = new double[total];
var estados = new int[total];
var next = -1;
var sw = Stopwatch.StartNew();
await Task.WhenAll(Enumerable.Range(0, conc).Select(async _ =>
{
    int i;
    while ((i = Interlocked.Increment(ref next)) < total)
    {
        var cod = $"S-{primera + i:D6}";
        var req = new HttpRequestMessage(HttpMethod.Post, $"/campanas/{campana}/pedidos") { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new("Bearer", Token(cod));
        req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var t = Stopwatch.GetTimestamp();
        try { using var r = await http.SendAsync(req); estados[i] = (int)r.StatusCode; await r.Content.ReadAsStringAsync(); }
        catch { estados[i] = 0; }
        latencias[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
    }
}));
sw.Stop();
Array.Sort(latencias);
double P(double p) => latencias[(int)Math.Ceiling(p * latencias.Length) - 1];
Console.WriteLine($"solicitudes={total} concurrencia={conc} duracion={sw.Elapsed.TotalSeconds:F1}s rps={total / sw.Elapsed.TotalSeconds:F0}");
Console.WriteLine($"p50={P(.5):F0}ms p95={P(.95):F0}ms p99={P(.99):F0}ms max={latencias[^1]:F0}ms");
Console.WriteLine("estados: " + string.Join(", ", estados.GroupBy(e => e).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")));
var ok = P(.95) < 500 && estados.All(e => e == 201);
Console.WriteLine(ok ? "RESULTADO: CUMPLE p95 < 500 ms" : "RESULTADO: NO CUMPLE");
return ok ? 0 : 1;
