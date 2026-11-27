using System;
using System.Collections.Generic;

namespace CustomBrowser;

public static class AdBlocker
{
    private static readonly HashSet<string> Domains = new(StringComparer.OrdinalIgnoreCase)
    {
        // Google / YouTube Ads & Trackers
        "doubleclick.net", "googlesyndication.com", "googleadservices.com", "adservice.google.com",
        "adservice.google.com.br", "adservice.google.pt", "google-analytics.com",
        "googletagmanager.com", "googletagservices.com", "2mdn.net",

        // Ad Networks & Exchanges
        "adnxs.com", "adsrvr.org", "adform.net", "adroll.com", "advertising.com",
        "amazon-adsystem.com", "casalemedia.com", "contextweb.com", "criteo.com", "criteo.net",
        "media.net", "moatads.com", "openx.net", "pubmatic.com", "rubiconproject.com",
        "bidswitch.net", "bidswitch.com", "smartadserver.com", "spotxchange.com", "spotx.tv",
        "taboola.com", "outbrain.com", "yieldmo.com", "zedo.com", "33across.com",
        "indexexchange.com", "sharethrough.com", "sovrn.com", "lijit.com", "teads.tv",
        "adtech.de", "adtechus.com", "ad.gt", "adsafeprotected.com", "flashtalking.com",
        "quantserve.com", "quantcast.com", "scorecardresearch.com", "mathtag.com", "turn.com",
        "adblade.com", "revcontent.com", "mgid.com", "gemini.yahoo.com", "adcolony.com",
        "applovin.com", "unityads.unity3d.com", "vungle.com", "inmobi.com", "chartboost.com",
        "propellerads.com", "popads.net", "popcash.net", "exoclick.com", "adsterra.com",
        "hilltopads.net", "ezoic.net", "ezojs.com", "mediavine.com", "adthrive.com",
        "cafemedia.com", "raptive.com", "360yield.com", "adition.com", "adocean.pl",
        "adswizz.com", "bidr.io", "bluekai.com", "demdex.net", "dotomi.com",
        "everesttech.net", "eyeota.net", "freewheel.tv", "gumgum.com",
        "improving.duckduckgo.com", "kargo.com", "krxd.net", "liadm.com", "liveintent.com",
        "liveramp.com", "lotame.com", "narrativ.com", "omtrdc.net", "oneriot.com",
        "parsely.com", "permutive.com", "pippio.com", "richrelevance.com", "rlcdn.com",
        "sascdn.com", "serving-sys.com", "simpli.fi", "sitescout.com", "sonobi.com",
        "stickyadstv.com", "tapad.com", "tidaltv.com", "tremorhub.com", "tribalfusion.com",
        "undertone.com", "viglink.com", "yieldlab.net", "zemanta.com",

        // Trackers / Analytics
        "hotjar.com", "hotjar.io", "mouseflow.com", "fullstory.com", "mixpanel.com",
        "segment.io", "segment.com", "amplitude.com", "clarity.ms", "crazyegg.com",
        "optimizely.com", "newrelic.com", "nr-data.net", "sentry.io", "bugsnag.com",
        "intercom.io", "intercomcdn.com", "yandex.ru", "mc.yandex.ru", "appsflyer.com",
        "adjust.com", "branch.io", "kochava.com", "singular.net", "heapanalytics.com",
        "kissmetrics.com", "logrocket.com", "pendo.io", "walkme.com", "chartbeat.com",
        "comscore.com", "effectivemeasure.net", "estat.com", "gemius.pl", "histats.com",
        "statcounter.com", "webtrends.com", "woopra.com",

        // Social Trackers / Pixels
        "connect.facebook.net", "pixel.facebook.com", "an.facebook.com",
        "platform.twitter.com", "analytics.twitter.com", "ads-twitter.com", "static.ads-twitter.com",
        "ads.linkedin.com", "px.ads.linkedin.com", "snap.licdn.com",
        "analytics.tiktok.com", "ads.tiktok.com", "business-api.tiktok.com",
        "ads.pinterest.com", "ct.pinterest.com", "log.pinterest.com", "trk.pinterest.com",
        "sc-static.net", "tr.snapchat.com", "events.reddit.com", "alb.reddit.com"
    };

    private static readonly string[] BlockedUrlKeywords =
    {
        "/pagead/",
        "/adserver/",
        "/adsystem/",
        "/ads/js/",
        "/ads.js",
        "/adsbygoogle",
        "/prebid",
        "/hb.js",
        "/gpt.js",
        "/pubads",
        "/adunit",
        "/bannerad",
        "/popunder",
        "/tracking.js",
        "/analytics.js",
        "/pixel.gif",
        "/beacon.js"
    };

    public static bool ShouldBlock(Uri uri)
    {
        if (uri == null) return false;

        string host = uri.Host;
        if (string.IsNullOrEmpty(host)) return false;

        // YouTube: bloquear apenas endpoints de anúncios e telemetria
        if (host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase))
        {
            string path = uri.AbsolutePath;
            return path.StartsWith("/api/stats/ads", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith("/api/stats/atr", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith("/pagead", StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith("/ptracking", StringComparison.OrdinalIgnoreCase) ||
                   path.Contains("/ad_break", StringComparison.OrdinalIgnoreCase);
        }

        // Verificar domínio exato e domínios pai
        string current = host;
        while (true)
        {
            if (Domains.Contains(current))
                return true;

            int dot = current.IndexOf('.');
            if (dot < 0 || dot == current.Length - 1)
                break;

            current = current[(dot + 1)..];
        }

        // Verificar caminhos típicos de anúncios
        string fullUrl = uri.AbsoluteUri;
        foreach (string keyword in BlockedUrlKeywords)
        {
            if (fullUrl.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public const string CosmeticScript = """
        (function() {
            const injectStyle = () => {
                if (document.getElementById('cb-adblock-style')) return;
                const style = document.createElement('style');
                style.id = 'cb-adblock-style';
                style.textContent = `
                    ins.adsbygoogle,
                    [id^="google_ads_iframe"],
                    [id^="div-gpt-ad"],
                    .adsbygoogle,
                    .ad-banner,
                    .ad-container,
                    .ad-wrapper,
                    .ad-slot,
                    .sponsored-content,
                    .taboola-container,
                    .outbrain-widget,
                    ytd-ad-slot-renderer,
                    ytd-banner-promo-renderer,
                    ytd-video-masthead-ad-v3-renderer,
                    ytd-primetime-promo-renderer,
                    ytd-promoted-sparkles-web-renderer,
                    ytd-display-ad-renderer,
                    ytd-in-feed-ad-layout-renderer,
                    ytd-statement-banner-renderer,
                    #masthead-ad,
                    #player-ads,
                    .ytp-ad-overlay-container,
                    .ytp-ad-message-container,
                    .ytp-ad-module {
                        display: none !important;
                        visibility: hidden !important;
                        height: 0 !important;
                        min-height: 0 !important;
                        pointer-events: none !important;
                    }
                `;
                (document.head || document.documentElement).appendChild(style);
            };

            if (document.documentElement) injectStyle();
            else window.addEventListener('DOMContentLoaded', injectStyle);

            if (location.hostname.includes('youtube.com')) {
                const cleanAds = (obj) => {
                    if (!obj || typeof obj !== 'object') return;
                    delete obj.adPlacements;
                    delete obj.playerAds;
                    delete obj.adSlots;
                };

                const origParse = JSON.parse;
                JSON.parse = function() {
                    const data = origParse.apply(this, arguments);
                    cleanAds(data);
                    return data;
                };

                if (window.Response && Response.prototype.json) {
                    const origJson = Response.prototype.json;
                    Response.prototype.json = async function() {
                        const data = await origJson.apply(this, arguments);
                        cleanAds(data);
                        return data;
                    };
                }

                setInterval(() => {
                    injectStyle();
                    if (window.ytInitialPlayerResponse) {
                        cleanAds(window.ytInitialPlayerResponse);
                    }

                    const adShowing = document.querySelector('.ad-showing, .ad-interrupting');
                    const video = document.querySelector('video');
                    if (adShowing && video) {
                        video.muted = true;
                        if (isFinite(video.duration) && video.duration > 0) {
                            video.currentTime = video.duration;
                        }
                    }

                    const skipBtn = document.querySelector(
                        '.ytp-ad-skip-button, .ytp-ad-skip-button-modern, .ytp-skip-ad-button, .ytp-ad-overlay-close-button'
                    );
                    if (skipBtn) skipBtn.click();
                }, 250);
            }
        })();
        """;
}