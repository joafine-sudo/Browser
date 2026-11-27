using System;
using System.Linq;
using System.Net;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Titanium.Web.Proxy;
using Titanium.Web.Proxy.EventArguments;
using Titanium.Web.Proxy.Models;

namespace CustomBrowser;

public static class AdProxy
{
    private static ProxyServer? _proxyServer;
    public static bool IsRunning => _proxyServer != null;

    public static void Start(int port = 8000)
    {
        if (_proxyServer != null) return;

        _proxyServer = new ProxyServer();

        _proxyServer.CertificateManager.CreateRootCertificate(true);
        _proxyServer.CertificateManager.TrustRootCertificate(true);

        _proxyServer.BeforeRequest += OnRequest;
        _proxyServer.BeforeResponse += OnResponse;

        var endpoint = new ExplicitProxyEndPoint(IPAddress.Loopback, port, decryptSsl: true);
        _proxyServer.AddEndPoint(endpoint);

        _proxyServer.Start();
    }

    public static void Stop()
    {
        if (_proxyServer == null) return;
        try { _proxyServer.Stop(); } catch { }
        _proxyServer = null;
    }

    // Hosts conhecidos de anúncios do Google/YouTube, bloqueados mesmo que
    // não estejam na lista do AdBlocker (camada extra de segurança)
    private static readonly string[] YouTubeAdHosts =
    {
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "google-analytics.com",
        "googletagservices.com",
        "googletagmanager.com",
        "pagead2.googlesyndication.com",
        "static.doubleclick.net",
        "ad.doubleclick.net",
        "securepubads.g.doubleclick.net",
    };

    // Caminhos de endpoints de anúncios/telemetria do próprio youtube.com
    private static readonly string[] YouTubeAdPaths =
    {
        "/api/stats/ads",
        "/pagead/",
        "/ptracking",
        "/get_midroll_info",
        "/api/stats/qoe", // métricas de reprodução de anúncios
    };

    // 1. Usa a lista completa do AdBlocker a nível de proxy, mais a lista
    //    de hosts/paths de anúncios do YouTube acima
    private static async Task OnRequest(object sender, SessionEventArgs e)
    {
        var uri = e.HttpClient.Request.RequestUri;

        if (uri != null)
        {
            bool blocked = AdBlocker.ShouldBlock(uri);

            if (!blocked)
            {
                var host = uri.Host;
                blocked = YouTubeAdHosts.Any(h =>
                    host.Equals(h, StringComparison.OrdinalIgnoreCase) ||
                    host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
            }

            if (!blocked && uri.Host.Contains("youtube.com", StringComparison.OrdinalIgnoreCase))
            {
                var pathAndQuery = uri.PathAndQuery;
                blocked = YouTubeAdPaths.Any(p =>
                    pathAndQuery.Contains(p, StringComparison.OrdinalIgnoreCase));
            }

            if (blocked)
            {
                e.GenericResponse("Blocked by CustomBrowser AdProxy", HttpStatusCode.Forbidden);
                return;
            }
        }

        await Task.CompletedTask;
    }

    // Endpoints internos da API do YouTube que podem trazer blocos de anúncios
    private static readonly string[] YouTubeApiEndpoints =
    {
        "youtube.com/youtubei/v1/player",
        "youtube.com/youtubei/v1/next",
        "youtube.com/youtubei/v1/guide",
        "youtube.com/youtubei/v1/browse",
    };

    // Chaves JSON associadas a anúncios dentro das respostas da API do YouTube
    private static readonly string[] AdJsonKeys =
    {
        "adPlacements",
        "playerAds",
        "adSlots",
        "adBreakHeartbeatParams",
        "playerAdsModule",
        "adSlotsModule",
    };

    // 2. Limpa os anúncios das respostas da API interna do YouTube
    private static async Task OnResponse(object sender, SessionEventArgs e)
    {
        string url = e.HttpClient.Request.Url;

        if (!YouTubeApiEndpoints.Any(ep => url.Contains(ep, StringComparison.OrdinalIgnoreCase)))
            return;

        if (e.HttpClient.Response.StatusCode != 200)
            return;

        string body = await e.GetResponseBodyAsString();
        if (string.IsNullOrWhiteSpace(body))
            return;

        try
        {
            var jsonNode = JsonNode.Parse(body);
            if (jsonNode is not JsonObject jsonObject)
                return;

            bool modified = RemoveAdKeys(jsonObject);

            if (modified)
                e.SetResponseBodyString(jsonObject.ToJsonString());
        }
        catch
        {
        }
    }

    // Percorre o objeto JSON recursivamente para remover chaves de anúncios,
    // já que endpoints como /next e /browse aninham os anúncios mais fundo
    // do que a resposta simples do /player
    private static bool RemoveAdKeys(JsonObject jsonObject)
    {
        bool modified = false;

        foreach (var key in AdJsonKeys)
        {
            if (jsonObject.Remove(key))
                modified = true;
        }

        // Cópia da lista de propriedades porque vamos iterar enquanto
        // potencialmente a coleção é alterada mais abaixo na árvore
        foreach (var property in jsonObject.ToList())
        {
            switch (property.Value)
            {
                case JsonObject childObject:
                    if (RemoveAdKeys(childObject))
                        modified = true;
                    break;

                case JsonArray childArray:
                    foreach (var item in childArray)
                    {
                        if (item is JsonObject itemObject && RemoveAdKeys(itemObject))
                            modified = true;
                    }
                    break;
            }
        }

        return modified;
    }
}