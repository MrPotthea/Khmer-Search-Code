using Microsoft.Web.WebView2.Core;
using WV2 = Microsoft.Web.WebView2.WinForms.WebView2;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Khmer_Search
{
    public partial class Khmer_Search : Form
    {
        // ============================================================
        // STATE
        // ============================================================
        private readonly List<TabItem> tabs = new List<TabItem>();
        private TabItem activeTab;
        private bool isInitialized = false;

        private bool isHomePage = false;
        private bool showFavBar = true;
        private bool changePageMode = true;
        private bool adBlockEnabled = true;
        private CoreWebView2Environment env;

        private WV2 CurrentView => (isHomePage || activeTab == null) ? browser : activeTab.View;
        private CoreWebView2 Core => CurrentView?.CoreWebView2;
        private Color PageBg => darkMode ? Color.FromArgb(32, 33, 36) : Color.White;

        private bool isLoading = false;
        private int finishTicks = 0;

        // ============================================================
        // COLORS
        // ============================================================
        private static readonly Color Accent = Color.FromArgb(26, 115, 232);
        private static readonly Color StarOn = Color.FromArgb(251, 188, 4);

        private static Color TabActive = Color.White;
        private static Color TabInactive = Color.FromArgb(232, 234, 237);
        private static Color TabHover = Color.FromArgb(216, 219, 224);
        private static Color TextDark = Color.FromArgb(60, 64, 67);
        private static Color TextGray = Color.FromArgb(95, 99, 104);
        private static Color AddressIdle = Color.FromArgb(241, 243, 244);
        private static Color AddressFocus = Color.White;
        private static Color BarBg = Color.White;
        private static Color HoverBg = Color.FromArgb(232, 234, 237);

        private bool darkMode = false;

        // ============================================================
        // ACCOUNTS
        // ============================================================
        private class AccountDef
        {
            public string Name;
            public string LoginUrl;
            public string CookieUrl;
            public string[] Cookies;
            public string[] ExtraCookieUrls = new string[0];

            public AccountDef(string name, string loginUrl, string cookieUrl, params string[] cookies)
            {
                Name = name; LoginUrl = loginUrl; CookieUrl = cookieUrl; Cookies = cookies;
            }
        }

        private static readonly AccountDef[] accountDefs =
        {
            new AccountDef("Google",
                "https://accounts.google.com/ServiceLogin?hl=en",
                "https://accounts.google.com/", "SAPISID", "__Secure-1PSID", "SID")
                { ExtraCookieUrls = new[] { "https://www.google.com/", "https://www.youtube.com/" } },

            new AccountDef("YouTube",
                "https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fwww.youtube.com%2F",
                "https://www.youtube.com/", "SAPISID", "LOGIN_INFO", "__Secure-1PSID")
                { ExtraCookieUrls = new[] { "https://accounts.google.com/", "https://www.google.com/" } },

            new AccountDef("TikTok",
                "https://www.tiktok.com/login",
                "https://www.tiktok.com/", "sessionid", "sessionid_ss", "sid_tt"),

            new AccountDef("Facebook",
                "https://www.facebook.com/login",
                "https://www.facebook.com/", "c_user", "xs"),

            new AccountDef("Instagram",
                "https://www.instagram.com/accounts/login/",
                "https://www.instagram.com/", "sessionid", "ds_user_id"),

            new AccountDef("X (Twitter)",
                "https://x.com/i/flow/login",
                "https://x.com/", "auth_token"),

            new AccountDef("LinkedIn",
                "https://www.linkedin.com/login",
                "https://www.linkedin.com/", "li_at"),
        };

        private Dictionary<string, bool> accountStatus = new Dictionary<string, bool>();

        private bool IsConnected(AccountDef a) =>
            accountStatus.TryGetValue(a.Name, out var v) && v;

        private async Task RefreshAccountStatusAsync(bool rerenderHome)
        {
            try
            {
                var core = browser.CoreWebView2;
                if (core == null) return;
                var cm = core.CookieManager;

                var result = new Dictionary<string, bool>();
                foreach (var a in accountDefs)
                {
                    var cookies = await cm.GetCookiesAsync(a.CookieUrl);
                    result[a.Name] = cookies.Any(c =>
                        a.Cookies.Contains(c.Name, StringComparer.OrdinalIgnoreCase));
                }

                bool changed = result.Count != accountStatus.Count ||
                               result.Any(kv => !accountStatus.TryGetValue(kv.Key, out var old) || old != kv.Value);
                accountStatus = result;

                if (rerenderHome && changed) RefreshHomeIfShown();
            }
            catch { }
        }

        private void OpenAccount(AccountDef a)
        {
            var existing = tabs.FirstOrDefault(t => t.Loaded && SameUrl(t.Site.Url, a.LoginUrl));
            if (existing != null) SetActiveTabBySite(existing.Site);
            else OpenInNewTab(a.LoginUrl, a.Name);
        }

        private async Task SignOutAccountAsync(AccountDef a)
        {
            try
            {
                var cm = browser.CoreWebView2?.CookieManager;
                if (cm == null) return;

                var urls = new List<string> { a.CookieUrl };
                urls.AddRange(a.ExtraCookieUrls);
                foreach (var url in urls)
                {
                    var cookies = await cm.GetCookiesAsync(url);
                    foreach (var c in cookies) cm.DeleteCookie(c);
                }
                await RefreshAccountStatusAsync(true);
                MessageBox.Show(a.Name + " was signed out.\nReload the open tabs to see the change.",
                    "Accounts", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot sign out:\n\n" + ex.Message, "Accounts",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task SignOutAllAsync()
        {
            if (MessageBox.Show("Sign out of ALL websites? (all cookies are deleted)", "Accounts",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                browser.CoreWebView2?.CookieManager.DeleteAllCookies();
                await RefreshAccountStatusAsync(true);
                ReloadAllTabs();
            }
            catch { }
        }

        private void ReloadAllTabs()
        {
            foreach (var t in tabs)
                try { t.View?.CoreWebView2?.Reload(); } catch { }
        }

        private static bool IsAuthUrl(string uri)
        {
            if (string.IsNullOrEmpty(uri) || uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!Uri.TryCreate(uri, UriKind.Absolute, out var u)) return false;

            string h = u.Host.ToLowerInvariant();
            string p = u.AbsolutePath.ToLowerInvariant();

            if (h == "accounts.google.com" || h == "appleid.apple.com" ||
                h == "login.microsoftonline.com" || h == "login.live.com" ||
                h == "api.twitter.com")
                return true;

            bool pathAuth = p.Contains("login") || p.Contains("oauth") || p.Contains("dialog") ||
                            p.Contains("/auth") || p.Contains("authorize");

            return pathAuth && (h.EndsWith("facebook.com") || h.EndsWith("tiktok.com") ||
                                h.EndsWith("instagram.com") || h.EndsWith("x.com") ||
                                h.EndsWith("twitter.com") || h.EndsWith("linkedin.com") ||
                                h.EndsWith("github.com"));
        }

        private async void OpenAuthPopup(CoreWebView2NewWindowRequestedEventArgs e, CoreWebView2Deferral deferral)
        {
            AuthPopupForm form = null;
            try
            {
                form = new AuthPopupForm();
                form.Show(this);
                await form.InitAsync(env);
                e.NewWindow = form.Core;
            }
            catch
            {
                try { form?.Close(); } catch { }
            }
            finally
            {
                deferral.Complete();
            }
        }

        // ============================================================
        // AD-BLOCK : network rules (domains)
        // ============================================================
        private static readonly HashSet<string> blockedDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // ===== Google ads / analytics =====
            "doubleclick.net", "googlesyndication.com", "googleadservices.com",
            "google-analytics.com", "googletagmanager.com", "googletagservices.com",
            "adservice.google.com", "2mdn.net", "admob.com", "adsense.com",
            "googleads.g.doubleclick.net", "pagead2.googlesyndication.com",
            "tpc.googlesyndication.com", "stats.g.doubleclick.net",
            "cm.g.doubleclick.net", "ad.doubleclick.net",
            "static.doubleclick.net", "fls.doubleclick.net",
            "partner.googleadservices.com", "googleads4.g.doubleclick.net",
            "adclick.g.doubleclick.net", "securepubads.g.doubleclick.net",
            "adwords.google.com", "ads.google.com",

            // ===== Facebook / Meta trackers (connect.facebook.net NOT blocked) =====
            "pixel.facebook.com", "an.facebook.com", "ads.facebook.com",
            "graph.facebook.com", "business.facebook.com",
            "static.xx.fbcdn.net", "scontent.xx.fbcdn.net", "video.xx.fbcdn.net",
            "fbcdn.net", "facebook.net",

            // ===== Other social ads =====
            "ads-twitter.com", "ads.twitter.com", "analytics.twitter.com",
            "ads.linkedin.com", "ads.tiktok.com", "analytics.tiktok.com",
            "ads-api.tiktok.com", "ads-sg.tiktok.com", "business-api.tiktok.com",
            "pangleglobal.com", "pangle.io", "snap.licdn.com", "ads.pinterest.com",
            "ads.reddit.com", "events.redditmedia.com", "ads.redditmedia.com",
            "ads.youtube.com", "ads.youtube-nocookie.com",
            "ads.instagram.com", "ads.snapchat.com", "ads.tumblr.com",
            "ads.pinimg.com", "ads.yimg.com", "ads.yahoo.com",

            // ===== Ad networks / exchanges =====
            "adnxs.com", "adsrvr.org", "amazon-adsystem.com", "taboola.com", "outbrain.com",
            "criteo.com", "criteo.net", "moatads.com", "scorecardresearch.com", "quantserve.com",
            "serving-sys.com", "smartadserver.com", "rubiconproject.com", "pubmatic.com",
            "openx.net", "casalemedia.com", "advertising.com", "adroll.com", "bidswitch.net",
            "yieldmo.com", "adform.net", "adition.com", "contextweb.com", "33across.com",
            "sovrn.com", "lijit.com", "indexww.com", "gumgum.com", "sharethrough.com",
            "teads.tv", "media.net", "zedo.com", "mgid.com", "revcontent.com",
            "adcolony.com", "applovin.com", "unityads.unity3d.com",
            "inmobi.com", "smaato.net", "admixer.net", "adskeeper.com", "ad.gt",
            "appnexus.com", "adsymptotic.com", "adsafeprotected.com",
            "adtech.de", "adtechus.com", "adzerk.net",
            "advertising.aol.com", "ads.aol.com", "o.aolcdn.com",
            "brightroll.com", "btrll.com", "yieldmanager.com", "yieldoptimizer.com",
            "cpmpad.com", "dsp.io", "exponential.com",
            "eyewonder.com", "flashtalking.com", "gwallet.com",
            "interclick.com", "inadco.com", "intermarkets.net",
            "jivox.com", "kargo.com", "komoona.com", "kontera.com",
            "legolas-media.com", "liveintent.com", "lockerdome.com",
            "liverail.com", "madadsmedia.com", "madsense.com", "markit.com",
            "masoncordova.com", "media6degrees.com", "mediaplex.com",
            "mediamath.com", "meetads.com", "metanetwork.com", "mixpo.com",
            "moat.com", "mookie1.com", "mydsp.io",
            "narrative.io", "nativeads.com", "neodata.com", "netseer.com",
            "netmining.com", "nexage.com", "nrich.ai", "ntent.com",
            "nuffnang.com", "nuffnang.com.my", "oasisg.com", "omappapi.com",
            "onetag-sys.com", "onevision.com", "openx.com",
            "openxenterprise.com", "optaim.com", "optimatic.com",
            "optimeeze.com", "ora.tv", "owneriq.com",
            "pagefair.com", "perfectaudience.com", "performax.cz", "permodo.com",
            "petametrics.com", "pictela.net", "pixel.ad", "pixfuture.net",
            "plista.com", "pointroll.com", "polar.me",
            "po.st", "predictad.com", "premiumads.com",
            "prismamedia.com", "pro-market.net", "proximic.com",
            "pulse360.com", "pulsepoint.com", "q1media.com", "q1mediahydraplatform.com",
            "quantcast.com", "quantumad.com", "quisma.com",
            "radiumone.com", "realclick.co.kr", "realmedia.com", "recreativ.ru",
            "revenuehits.com", "revsci.net", "rfihub.com",
            "rkdms.com", "rlcdn.com", "rmxads.com", "rocketfuel.com",
            "rtbidder.net", "samba.tv",
            "sayside.com", "scanscout.com", "scoota.com",
            "seekads.net", "sekindo.com",
            "sightengine.com", "simpli.fi", "sitescout.com", "skimlinks.com",
            "smaato.com", "smartclip.net",
            "smowtion.com", "snap.com", "snapads.com", "socdm.com",
            "sonobi.com", "specificmedia.com", "sponsorads.de",
            "spotx.tv", "spotxchange.com", "springserve.com", "srv.stackadapt.com",
            "stackadapt.com", "stickyadstv.com", "storygize.net",
            "supersonicads.com", "survata.com", "swoop.com", "tailtarget.com",
            "tapjoy.com", "tapit.com",
            "telaria.com", "tensing.com", "theadx.com",
            "thebrighttag.com", "themoneytizer.com", "thinglink.com",
            "tidaltv.com", "tinkoff.ru", "tiser.com", "tmgr.net",
            "torchad.com", "touchads.com", "tradelab.fr", "tradingdesk.com",
            "trafficjunky.net", "tremorhub.com", "tremormedia.com", "trendpro.com",
            "triggit.com", "triplelift.com", "trklnks.com", "trovit.com",
            "trueffect.com", "trustx.org", "tubemogul.com", "turn.com",
            "undertone.com", "unicornmedia.com", "unrulymedia.com", "uplynk.com",
            "usemax.de", "vagustmedia.com", "valassisdigital.com", "veruta.com",
            "vibrantmedia.com", "videologygroup.com", "vidible.tv", "vidora.com",
            "viewablemedia.com", "vindicosuite.com", "visiblemeasures.com", "vizu.com",
            "vntsm.com", "voxel.net", "vuukle.com", "weborama.com", "weborama.fr",
            "webtrendslive.com", "whisbi.com", "wideorbit.com", "widgetserver.com",
            "widespace.com", "xaxis.com", "yieldlab.net", "yieldtraffic.com",
            "yumenetworks.com", "zergnet.com", "zqtk.net",

            // ===== Pop-up / pop-under networks =====
            "popads.net", "popcash.net", "propellerads.com", "exoclick.com",
            "juicyads.com", "adsterra.com", "clickadu.com",
            "hilltopads.net", "richpush.co", "popmyads.com", "poponclick.com",
            "popuptraffic.com", "adcash.com", "clickaine.com", "adf.ly",
            "shorte.st", "ouo.io", "linkvertise.com", "bc.vc",
            "adfoc.us", "ay.gy", "adfly.com",
            "propellerads.net", "adsterra.net", "adsterra.org",
            "pushnami.com", "pushengage.com", "izooto.com",
            "onesignal.com", "sendpulse.com", "splashpush.com", "webpushr.com",
            "pushtory.com", "pushassist.com", "pushcrew.com",
            "notifystat.com", "push.world", "push4site.com", "notix.io",
            "push-man.com", "pushden.com", "pushpay.com", "pusher.com",

            // ===== Trackers =====
            "demdex.net", "bluekai.com", "krxd.net", "everesttech.net", "tapad.com",
            "hotjar.com", "hotjar.io", "mouseflow.com", "fullstory.com", "mixpanel.com",
            "segment.io", "segment.com", "amplitude.com", "heapanalytics.com",
            "kissmetrics.com", "chartbeat.com", "chartbeat.net", "crazyegg.com",
            "clicktale.net", "luckyorange.com", "inspectlet.com", "smartlook.com",
            "logrocket.com", "bugsnag.com", "rollbar.com", "sentry.io",
            "newrelic.com", "nr-data.net", "datadoghq.com", "pingdom.net",
            "statcounter.com", "histats.com", "woopra.com", "matomo.org",
            "piwik.org", "piwik.pro", "clicky.com", "getclicky.com",
            "optimizely.com", "vwo.com", "abtasty.com", "kameleoon.com",
            "convert.com", "monetate.net", "dynamicyield.com",
            "bounceexchange.com", "bouncex.com", "qualaroo.com",
            "userreport.com", "userzoom.com", "usabilitytools.com", "walkme.com",
            "whatfix.com", "intercom.io", "intercom.com", "drift.com",
            "livechatinc.com", "olark.com", "zendesk.com", "freshdesk.com",
            "tawk.to", "tidio.com", "crisp.chat", "hubspot.com",
            "hs-scripts.com", "hs-analytics.net", "hsforms.com", "hsforms.net",
            "hubspot.net", "hsleadflows.net", "hsappstatic.net", "hs-banner.com",
            "marketo.com", "marketo.net", "mktoresp.com", "mktossl.com",
            "pardot.com", "pipplet.com", "act-on.com", "actonsoftware.com",
            "salesforce.com", "force.com", "salesforceliveagent.com",
            "eloqua.com", "en25.com", "responsys.net",
            "adobedtm.com", "omtrdc.net", "2o7.net", "adobetag.com",

            // ===== Misc ad networks =====
            "adlooxtracking.com", "adspirit.de", "adtelligence.de", "aduptech.com",
            "advolution.de", "adwise.ch", "adyoulike.com", "affili.net",
            "affiliation-france.com", "affiliation.net", "affiliationpartner.com",
            "affiliator.com", "affinity.com", "affinity.net"
        };

        // ============================================================
        // AD-BLOCK : network rules (URL parts — paths & queries only)
        // ============================================================
        private static readonly string[] blockedUrlParts =
        {
            // ===== YouTube ad endpoints (SAFE — no freeze) =====
            "youtube.com/pagead/",
            "youtube.com/get_midroll_info",
            "youtube.com/ptracking",
            "youtube.com/api/stats/ads",
            "youtube.com/api/stats/atr",
            "youtube.com/player/ad_break",

            // ===== Google ad query strings =====
            "adformat=", "&ad_type=", "?ad_type=",
            "/pagead/", "/adsense/", "/doubleclick/",
            "/ads/ga-audiences", "/pagead/aclk", "/pagead/conversion",
            "/pagead/viewthroughconversion", "/pagead/remarketing",

            // ===== Facebook ad/tracker paths =====
            "facebook.com/tr/", "facebook.com/tr?", "facebook.com/ads/",
            "facebook.com/ads/action", "facebook.com/business/ads",
            "connect.facebook.net/en_us/fbevents.js",
            "connect.facebook.net/signals/",
            "connect.facebook.net/en_us/sdk/xfbml",

            // ===== TikTok ad paths =====
            "tiktok.com/api/ad/", "tiktok.com/api/commerce/ad",
            "tiktok.com/api/ads/", "tiktok.com/api/v1/ad",
            "tiktok.com/api/promotion/",

            // ===== Instagram ad paths =====
            "instagram.com/api/v1/ads/",
            "instagram.com/api/v1/media/ads",

            // ===== Twitter/X ad paths =====
            "twitter.com/ads/", "x.com/ads/",
            "twitter.com/i/ads/", "x.com/i/ads/"
        };

        // ============================================================
        // AD-BLOCK : cosmetic + behaviour script
        // ============================================================
        private const string cosmeticAdBlockScript = @"
(function () {
  try {
    if (!/^https?:$/.test(location.protocol)) return;
    var h = location.hostname;
    if (/^(localhost|127\.|10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)/.test(h)) return;
    if (/^(accounts\.google\.com|appleid\.apple\.com|login\.microsoftonline\.com|login\.live\.com)$/.test(h)) return;
    if (window.__khmerAdBlock) return;
    window.__khmerAdBlock = true;

    /* ================= 1. CSS hiding ================= */
    var css = `
      ins.adsbygoogle, .adsbygoogle, [id^=google_ads], [id^=div-gpt-ad],
      [data-ad-slot], [data-ad-client], [data-ad-format], [data-google-query-id],
      iframe[src*=""doubleclick.net""], iframe[src*=""googlesyndication.com""],
      iframe[src*=""/ads/""], iframe[src*=""adservice""], iframe[src*=""adnxs""],
      a[href*=""doubleclick.net""], a[href*=""googleadservices.com""],
      a[href*=""/pagead/""], a[href*=""adservice.google""],
      [aria-label=""Advertisement""], [aria-label=""Advertisements""],
      [aria-label=""Sponsored""], [aria-label=""Promoted""],
      [class~=ad-banner], [class~=ad-container], [class~=ad-slot],
      [class~=banner-ad], [class~=advert], [class~=advertisement],
      [id~=advertisement], [class~=sponsored-ad], [class*=sponsored],
      [class*=advertorial], [class*=adsbygoogle], [class*=ad-unit],
      [class*=ad-wrapper], [class*=ad-block], [class*=ad-placeholder],
      [id*=ad-banner], [id*=ad-container], [id*=ad-slot],
      #masthead-ad, #player-ads, #offer-module, #ad-top, #ad-bottom,
      #ad-left, #ad-right, #ad-sidebar, #ad-header, #ad-footer,
      .ytp-ad-overlay-container, .ytp-ad-text-overlay,
      .ytp-ad-image-overlay, .ytp-ad-survey, .ytp-ad-overlay-slot,
      .ytp-paid-content-overlay, .ytp-ad-progress-list,
      .ytp-ad-player-overlay, .ytp-ad-module,
      .ytp-ad-skip-button-container, .ytp-ad-skip-button-slot,
      ytd-promoted-sparkles-web-renderer, ytd-display-ad-renderer,
      ytd-promoted-video-renderer, ytd-in-feed-ad-layout-renderer,
      ytd-ad-slot-renderer, ytd-banner-promo-renderer,
      ytd-statement-banner-renderer, ytd-companion-slot-renderer,
      ytd-action-companion-ad-renderer,
      ytd-player-legacy-desktop-watch-ads-renderer,
      ytd-rich-item-renderer:has(ytd-ad-slot-renderer),
      #related ytd-compact-promoted-video-renderer,
      #related ytd-promoted-sparkles-web-renderer,
      ytd-rich-item-renderer[is-ad], ytd-rich-section-renderer[is-ad],
      div[data-pagelet^=""FeedUnit_""][data-pagelet$=""Ad""],
      div[data-pagelet=""RightColumn""] div[aria-label=""Advertisements""],
      div[data-pagelet=""RightColumn""] div[aria-label=""Sponsored""],
      div[data-testid=""cellInnerDiv""]:has(div[data-testid=""placementTracking""]),
      div[data-testid=""placementTracking""],
      div[role=""feed""] div[aria-label=""Sponsored""],
      div[role=""feed""] div:has(a[href*=""/ads/""]),
      [data-e2e=""recommend-list-item-container""]:has([data-e2e=""video-desc-ad""]),
      article:has([aria-label=""Sponsored""]),
      article:has(a[href*=""/ads/""]) {
        display: none !important;
      }`;
    function addStyle() {
      var s = document.createElement('style');
      s.textContent = css;
      (document.head || document.documentElement).appendChild(s);
    }
    if (document.documentElement) addStyle();
    else document.addEventListener('DOMContentLoaded', addStyle);

    /* ================= 2. Block pop-ups without user click ================= */
    var oldOpen = window.open;
    window.open = function () {
      if (navigator.userActivation && !navigator.userActivation.isActive) return null;
      return oldOpen.apply(this, arguments);
    };

    /* ================= 3. YOUTUBE — block ads entirely ================= */
    var isYT = /(^|\.)youtube\.com$/.test(h);

    if (isYT) {
      /* 3a. Patch the player JSON BEFORE the player reads it. */
      try {
        var patchJson = function (text) {
          if (!text || (text.indexOf('adPlacements') < 0 &&
                        text.indexOf('adSlots') < 0 &&
                        text.indexOf('playerAds') < 0 &&
                        text.indexOf('adBreakHeartbeatParams') < 0)) return text;
          try {
            var j = JSON.parse(text);
            var dirty = false;
            if (j.adPlacements) { j.adPlacements = []; dirty = true; }
            if (j.adSlots) { j.adSlots = []; dirty = true; }
            if (j.playerAds) { j.playerAds = []; dirty = true; }
            if (j.adBreakHeartbeatParams) { delete j.adBreakHeartbeatParams; dirty = true; }
            if (j.playerResponse) {
              var pr = j.playerResponse;
              if (pr.adPlacements) { pr.adPlacements = []; dirty = true; }
              if (pr.adSlots) { pr.adSlots = []; dirty = true; }
              if (pr.playerAds) { pr.playerAds = []; dirty = true; }
              if (pr.adBreakHeartbeatParams) { delete pr.adBreakHeartbeatParams; dirty = true; }
            }
            return dirty ? JSON.stringify(j) : text;
          } catch (e) { return text; }
        };
        var origJsonParse = JSON.parse;
        JSON.parse = function (text) {
          try { text = patchJson(text); } catch (e) {}
          return origJsonParse.call(this, text);
        };
      } catch (e) {}

      /* 3b. Force-skip any ad that still starts by SEEKING to the end. */
      var lastAdVideo = null;
      var enforce = function () {
        try {
          var player = document.querySelector('#movie_player');
          var v = document.querySelector('video.html5-main-video');
          if (!player || !v) return;

          var adShowing = player.classList.contains('ad-showing') ||
                          player.classList.contains('ad-interrupting');

          if (adShowing) {
            lastAdVideo = v;
            var btns = player.querySelectorAll(
              '.ytp-ad-skip-button, .ytp-ad-skip-button-modern, ' +
              '.ytp-skip-ad-button, .ytp-ad-skip-button-container button, ' +
              '.ytp-ad-survey-answer-button');
            btns.forEach(function (b) { try { b.click(); } catch (e) {} });

            try {
              if (v.duration && isFinite(v.duration) && v.duration > 0) {
                v.currentTime = v.duration;
              }
              if (v.playbackRate !== 16) v.playbackRate = 16;
              v.muted = true;
              if (v.paused) v.play().catch(function(){});
            } catch (e) {}

            var ov = player.querySelectorAll(
              '.ytp-ad-overlay-slot, .ytp-ad-image-overlay, ' +
              '.ytp-ad-text-overlay, .ytp-ad-player-overlay');
            ov.forEach(function (el) { el.style.display = 'none'; });
          } else {
            if (lastAdVideo) {
              try {
                lastAdVideo.playbackRate = 1;
                lastAdVideo.muted = false;
              } catch (e) {}
              lastAdVideo = null;
            }
          }
        } catch (e) {}
      };
      setInterval(enforce, 100);

      try {
        new MutationObserver(function () { enforce(); }).observe(
          document.documentElement, { childList: true, subtree: true });
      } catch (e) {}
    }

    /* ================= 4. SPONSORED POSTS / VIDEO ADS in feeds ================= */
    var feedSel = null;
    if (/(^|\.)facebook\.com$/.test(h)) {
      feedSel = 'div[role=feed] > div, div[data-pagelet^=FeedUnit_]';
    } else if (/(^|\.)instagram\.com$/.test(h)) {
      feedSel = 'article';
    } else if (/(^|\.)tiktok\.com$/.test(h)) {
      feedSel = 'div[data-e2e=recommend-list-item-container], article';
    }

    if (feedSel) {
      var sponsoredRe = /(^|\s)(Sponsored|Promoted|Paid partnership|ឧបត្ថម្ភ|广告|광고|Publicité|Gesponsert|Patrocinado)(\s|$)/i;
      var scanPending = false;
      var hideSponsored = function () {
        scanPending = false;
        document.querySelectorAll(feedSel).forEach(function (post) {
          if (post.style.display === 'none') return;
          var t = post.innerText || '';
          if (sponsoredRe.test(t) ||
              post.querySelector('a[href*=""/ads/""], a[href*=""ads.tiktok.com""], ' +
                                 'div[data-testid=""placementTracking""], ' +
                                 '[aria-label=""Sponsored""]')) {
            post.style.display = 'none';
            post.querySelectorAll('video').forEach(function (v) {
              try { v.pause(); v.muted = true; } catch (e) {}
            });
          }
        });
      };
      var scheduleScan = function () {
        if (!scanPending) { scanPending = true; setTimeout(hideSponsored, 300); }
      };
      setInterval(hideSponsored, 1500);
      new MutationObserver(scheduleScan).observe(
        document, { childList: true, subtree: true });
    }
  } catch (err) { }
})();
";

        // ============================================================
        // AUTOFILL script template
        // ============================================================
        private const string fillScriptTemplate = @"
(function () {
    const username = __USER__;
    const password = __PASS__;
    const passField = document.querySelector('input[type=password]');
    if (!passField) return 'NO_LOGIN_FORM';
    let userField = document.querySelector(
        'input[autocomplete=username], input[name*=user i], ' +
        'input[id*=user i], input[name*=login i], input[type=email]');
    if (!userField) {
        userField = Array.from(document.querySelectorAll('input'))
            .find(el => el.type === 'text' && el.offsetParent !== null);
    }
    if (!userField) return 'USERNAME_FIELD_NOT_FOUND';
    const setValue = (element, value) => {
        const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
        setter.call(element, value);
        element.dispatchEvent(new Event('input', { bubbles: true }));
        element.dispatchEvent(new Event('change', { bubbles: true }));
    };
    setValue(userField, username);
    setValue(passField, password);
    return 'FILLED';
})();
";

        // ============================================================
        // HOME PAGE CSS / JS
        // ============================================================
        private const string homeCss = @"
*{box-sizing:border-box}
body{margin:0;font-family:'Segoe UI',Arial,sans-serif;background:#fff;color:#202124}
.wrap{max-width:880px;margin:0 auto;padding:16px 24px 40px}
.sub{text-align:center;color:#5f6368;margin:6px 0 30px;font-size:15px}
.search{display:flex;align-items:center;border:1px solid #dfe1e5;border-radius:30px;padding:0 8px 0 22px;height:56px;box-shadow:0 1px 6px rgba(32,33,36,.12);transition:box-shadow .15s}
.search:focus-within{box-shadow:0 2px 14px rgba(32,33,36,.28);border-color:transparent}
.search input{flex:1;border:0;outline:0;font-size:17px;background:transparent;font-family:inherit}
.search button{border:0;background:#1a73e8;color:#fff;border-radius:22px;height:40px;padding:0 24px;font-size:14px;cursor:pointer;font-family:inherit}
.search button:hover{background:#1765cc}
.engines{display:flex;gap:8px;justify-content:center;margin:16px 0 8px}
.chip{padding:6px 16px;border-radius:16px;background:#f1f3f4;font-size:13px;cursor:pointer;user-select:none;color:#3c4043}
.chip:hover{background:#e8eaed}
.chip.on{background:#e8f0fe;color:#1967d2;font-weight:600}
h2{font-size:12px;text-transform:uppercase;letter-spacing:.9px;color:#5f6368;margin:34px 0 10px;font-weight:600}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(124px,1fr));gap:12px}
.tile{display:flex;flex-direction:column;align-items:center;padding:16px 8px 12px;border-radius:14px;cursor:pointer;text-align:center;transition:background .12s}
.tile:hover{background:#f1f3f4}
.ic{width:48px;height:48px;border-radius:50%;color:#fff;font-size:20px;font-weight:600;display:flex;align-items:center;justify-content:center;margin-bottom:9px}
.nm{font-size:13px;max-width:108px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;color:#3c4043}
.ok{color:#188038;font-weight:600}
.empty{color:#9aa0a6;font-size:13px;padding:6px 2px}
";

        private const string homeDarkCss = @"
body.dark{background:#202124;color:#e8eaed;color-scheme:dark}
.dark .sub,.dark h2,.dark .empty{color:#9aa0a6}
.dark .search{background:#303134;border-color:#5f6368}
.dark .search input{color:#e8eaed}
.dark .chip{background:#3c4043;color:#e8eaed}
.dark .chip:hover{background:#4a4d51}
.dark .chip.on{background:#394457;color:#8ab4f8}
.dark .tile:hover{background:#303134}
.dark .nm{color:#e8eaed}
.dark .ok{color:#81c995}
";

        private const string homeJs = @"
var engines={google:'https://www.google.com/search?q=',bing:'https://www.bing.com/search?q=',ddg:'https://duckduckgo.com/?q=',yt:'https://www.youtube.com/results?search_query='};
var engine='google';
var q=document.getElementById('q');
function send(m){ try{ window.chrome.webview.postMessage(m); }catch(e){} }
function looksUrl(t){
  if(/\s/.test(t)) return false;
  return /^[a-z][a-z0-9+.-]*:\/\//i.test(t) || /^localhost(:\d+)?(\/.*)?$/i.test(t) || /^[\w-]+(\.[\w-]+)+(:\d+)?(\/.*)?$/.test(t);
}
function go(){
  var t=q.value.trim(); if(!t) return;
  send('go:'+(looksUrl(t)?t:engines[engine]+encodeURIComponent(t)));
}
document.getElementById('btn').addEventListener('click',go);
q.addEventListener('keydown',function(e){ if(e.key==='Enter') go(); });
q.addEventListener('input',function(){
  var v=q.value.trim().toLowerCase();
  document.querySelectorAll('.tile').forEach(function(t){
    t.style.display=(!v||t.dataset.name.indexOf(v)>=0)?'':'none';
  });
});
document.querySelectorAll('.chip').forEach(function(c){
  c.addEventListener('click',function(){
    document.querySelectorAll('.chip').forEach(function(x){x.classList.remove('on');});
    c.classList.add('on'); engine=c.dataset.e; q.focus();
  });
});
document.querySelectorAll('.tile').forEach(function(t){
  t.addEventListener('click',function(){ send(t.dataset.msg); });
});
q.focus();
";

        private static readonly string[] tilePalette =
        {
            "#1a73e8", "#e8710a", "#188038", "#d93025", "#9334e6", "#00897b", "#c2185b", "#5f6368"
        };

        private static string TileColor(string name)
        {
            int sum = 0;
            foreach (char c in name ?? "") sum += c;
            return tilePalette[sum % tilePalette.Length];
        }

        private static string TileLetter(string name)
        {
            name = (name ?? "").Trim();
            return name.Length == 0 ? "?" : char.ToUpperInvariant(name[0]).ToString();
        }

        private void AppendTile(StringBuilder sb, string name, string msg, bool connectedBadge = false)
        {
            sb.Append("<div class='tile' data-msg='").Append(WebUtility.HtmlEncode(msg))
              .Append("' data-name='").Append(WebUtility.HtmlEncode((name ?? "").ToLowerInvariant())).Append("'>")
              .Append("<div class='ic' style='background:").Append(TileColor(name)).Append("'>")
              .Append(WebUtility.HtmlEncode(TileLetter(name))).Append("</div>")
              .Append("<div class='nm' title='").Append(WebUtility.HtmlEncode(name)).Append("'>")
              .Append(WebUtility.HtmlEncode(name));
            if (connectedBadge) sb.Append(" <span class='ok'>✓</span>");
            sb.Append("</div></div>");
        }

        private string BuildHomeHtml()
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset='utf-8'><title>Khmer Search</title><style>")
              .Append(homeCss).Append(homeDarkCss)
              .Append("</style></head><body").Append(darkMode ? " class='dark'" : "")
              .Append("><div class='wrap'>");

            sb.Append("<div class='sub'>Search the web or type a website address</div>");
            sb.Append("<div class='search'><input id='q' type='text' autocomplete='off' placeholder='Search Google or type a URL'>")
              .Append("<button id='btn'>Search</button></div>");
            sb.Append("<div class='engines'>")
              .Append("<div class='chip on' data-e='google'>Google</div>")
              .Append("<div class='chip' data-e='bing'>Bing</div>")
              .Append("<div class='chip' data-e='ddg'>DuckDuckGo</div>")
              .Append("<div class='chip' data-e='yt'>YouTube</div></div>");

            sb.Append("<h2>My sites</h2><div class='grid'>");
            if (sites.Count == 0) sb.Append("<div class='empty'>No sites yet. Open a page and click the ☆ star to add it here.</div>");
            for (int i = 0; i < sites.Count; i++)
                AppendTile(sb, sites[i].Name, "site:" + i);
            sb.Append("</div>");

            sb.Append("<h2>Connect accounts</h2><div class='grid'>");
            for (int i = 0; i < accountDefs.Length; i++)
                AppendTile(sb, accountDefs[i].Name, "acct:" + i, IsConnected(accountDefs[i]));
            sb.Append("</div>");

            sb.Append("<h2>Favorites</h2><div class='grid'>");
            if (favorites.Count == 0) sb.Append("<div class='empty'>No favorites yet. Click the ☆ star in the address bar to add the current page.</div>");
            foreach (var f in favorites)
                AppendTile(sb, f.Title, "go:" + f.Url);
            sb.Append("</div>");

            sb.Append("</div><script>").Append(homeJs).Append("</script></body></html>");
            return sb.ToString();
        }

        private void ShowHomePage()
        {
            var core = browser.CoreWebView2;
            if (core == null) return;

            activeTab = null;
            currentSite = null;
            SetHomeMode(true);
            foreach (var t in tabs) ApplyTabColors(t, false);

            core.NavigateToString(BuildHomeHtml());
            SyncChrome();

            _ = RefreshAccountStatusAsync(true);
        }

        private void RefreshHomeIfShown()
        {
            if (isHomePage && browser.CoreWebView2 != null)
                browser.CoreWebView2.NavigateToString(BuildHomeHtml());
        }

        private void Browser_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!isHomePage) return;

            string msg;
            try { msg = e.TryGetWebMessageAsString(); }
            catch { return; }
            if (string.IsNullOrEmpty(msg)) return;

            if (msg.StartsWith("go:", StringComparison.Ordinal))
            {
                string url = BuildNavigationUrl(msg.Substring(3).Trim());
                if (Uri.TryCreate(url, UriKind.Absolute, out var u) &&
                    (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps))
                {
                    var fav = favorites.FirstOrDefault(f => SameUrl(f.Url, url));
                    OpenInNewTab(url, fav?.Title);
                }
            }
            else if (msg.StartsWith("site:", StringComparison.Ordinal) &&
                     int.TryParse(msg.Substring(5), out int idx) &&
                     idx >= 0 && idx < sites.Count)
            {
                OpenSiteFromHome(sites[idx]);
            }
            else if (msg.StartsWith("acct:", StringComparison.Ordinal) &&
                     int.TryParse(msg.Substring(5), out int ai) &&
                     ai >= 0 && ai < accountDefs.Length)
            {
                OpenAccount(accountDefs[ai]);
            }
        }

        // ============================================================
        // MODELS
        // ============================================================
        private class SiteConfig
        {
            public string Name { get; set; }
            public string Url { get; set; }

            [JsonIgnore]
            public bool Temp { get; set; }
        }

        private class TabItem
        {
            public SiteConfig Site;
            public Button TabButton;
            public Button CloseButton;
            public Panel TabContainer;
            public Panel AccentBar;

            public WV2 View;
            public bool Loaded;
            public bool Creating;
            public string AdScriptId;
        }

        private class Credential
        {
            public string Url { get; set; }
            public string Username { get; set; }
            public string Password { get; set; }
        }

        private static string DataFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Khmer Search");

        private readonly string sitesFile = Path.Combine(DataFolder, "sites.json");
        private readonly string credFile = Path.Combine(DataFolder, "credentials.json");
        private readonly string favoritesFile = Path.Combine(DataFolder, "favorites.json");
        private readonly string themeFile = Path.Combine(DataFolder, "theme.txt");
        private readonly string logoFile = Path.Combine(DataFolder, "logo.png");

        private List<SiteConfig> sites = new List<SiteConfig>();
        private SiteConfig currentSite;
        private List<Credential> savedCredentials = new List<Credential>();
        private List<FavoriteItem> favorites = new List<FavoriteItem>();

        // ============================================================
        // CONSTRUCTOR
        // ============================================================
        public Khmer_Search()
        {
            InitializeComponent();

            LoadTheme();
            LoadSites();
            LoadCredentials();
            LoadFavorites();

            ApplyTheme();
            RebuildTabs();
            RebuildFavBar();
        }

        // ============================================================
        // THEME
        // ============================================================
        private void LoadTheme()
        {
            try { darkMode = File.Exists(themeFile) && File.ReadAllText(themeFile).Trim() == "dark"; }
            catch { darkMode = false; }
        }

        private void SaveTheme()
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllText(themeFile, darkMode ? "dark" : "light");
            }
            catch { }
        }

        private void BtnTheme_Click(object sender, EventArgs e)
        {
            darkMode = !darkMode;
            SaveTheme();
            ApplyTheme();
        }

        private void StyleFlat(Button b, Color back, Color hover)
        {
            b.BackColor = back;
            b.ForeColor = TextGray;
            b.FlatAppearance.MouseOverBackColor = hover;
        }

        private void ApplyTheme()
        {
            if (darkMode)
            {
                TabActive = Color.FromArgb(53, 54, 58);
                TabInactive = Color.FromArgb(32, 33, 36);
                TabHover = Color.FromArgb(60, 64, 67);
                TextDark = Color.FromArgb(232, 234, 237);
                TextGray = Color.FromArgb(154, 160, 166);
                AddressIdle = Color.FromArgb(32, 33, 36);
                AddressFocus = Color.FromArgb(41, 42, 45);
                BarBg = Color.FromArgb(53, 54, 58);
                HoverBg = Color.FromArgb(75, 78, 82);
            }
            else
            {
                TabActive = Color.White;
                TabInactive = Color.FromArgb(232, 234, 237);
                TabHover = Color.FromArgb(216, 219, 224);
                TextDark = Color.FromArgb(60, 64, 67);
                TextGray = Color.FromArgb(95, 99, 104);
                AddressIdle = Color.FromArgb(241, 243, 244);
                AddressFocus = Color.White;
                BarBg = Color.White;
                HoverBg = Color.FromArgb(232, 234, 237);
            }

            Color pageBg = darkMode ? Color.FromArgb(32, 33, 36) : Color.White;

            BackColor = BarBg;
            tabBarPanel.BackColor = TabInactive;
            tabStrip.BackColor = TabInactive;
            StyleFlat(btnNewTab, TabInactive, TabHover);

            navPanel.BackColor = BarBg;
            foreach (var b in new[] { btnBack, btnForward, btnReload, btnHomeNav, btnTheme, btnFav, btnMenu })
                StyleFlat(b, BarBg, HoverBg);

            addressHost.BackColor = BarBg;
            addressHost.FillColor = txtAddress.Focused ? AddressFocus : AddressIdle;
            addressHost.BorderColor = txtAddress.Focused ? Accent : Color.Transparent;
            txtAddress.BackColor = addressHost.FillColor;
            txtAddress.ForeColor = TextDark;
            addressHost.Invalidate();

            loadingTrack.BackColor = TabInactive;
            favBar.BackColor = BarBg;
            logoPanel.BackColor = pageBg;
            picLogo.BackColor = pageBg;
            try { browser.DefaultBackgroundColor = pageBg; } catch { }
            viewHost.BackColor = pageBg;
            foreach (var t in tabs)
            {
                try { if (t.View != null) t.View.DefaultBackgroundColor = pageBg; } catch { }
            }

            btnTheme.Text = darkMode ? "☀" : "☾";

            foreach (var t in tabs) ApplyTabColors(t, false);
            LoadLogo();
            RebuildFavBar();
            UpdateFavStar();
            ApplyWebTheme();
            RefreshHomeIfShown();
        }

        private void ApplyWebTheme()
        {
            try
            {
                var core = browser.CoreWebView2;
                if (core == null) return;
                core.Profile.PreferredColorScheme = darkMode
                    ? CoreWebView2PreferredColorScheme.Dark
                    : CoreWebView2PreferredColorScheme.Light;
            }
            catch { }
        }

        // ============================================================
        // HOME LOGO
        // ============================================================
        private void LoadLogo()
        {
            Image old = picLogo.Image;
            Image img = null;

            try
            {
                if (File.Exists(logoFile))
                {
                    using (var fs = new FileStream(logoFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var tmp = Image.FromStream(fs))
                        img = new Bitmap(tmp);
                }
            }
            catch { img = null; }

            if (img == null) img = BuildDefaultLogo();

            picLogo.Image = img;
            old?.Dispose();
        }

        private Image BuildDefaultLogo()
        {
            var bmp = new Bitmap(420, 90);
            using (var g = Graphics.FromImage(bmp))
            using (var f = new Font("Segoe UI", 38F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var b1 = new SolidBrush(TextDark))
            using (var b2 = new SolidBrush(Accent))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                float x = 5;
                g.DrawString("Khmer ", f, b1, x, 18);
                float w = g.MeasureString("Khmer ", f).Width - 12;
                g.DrawString("Search", f, b2, x + w, 18);
            }
            return bmp;
        }

        private void PicLogo_DoubleClick(object sender, EventArgs e) => ChooseLogo();

        private void ChooseLogo()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Choose home page logo",
                Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(DataFolder);
                    using (var tmp = Image.FromFile(dlg.FileName))
                    using (var copy = new Bitmap(tmp))
                        copy.Save(logoFile, System.Drawing.Imaging.ImageFormat.Png);
                    LoadLogo();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Cannot load image:\n\n" + ex.Message, "Logo",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void SetHomeMode(bool home)
        {
            isHomePage = home;
            logoPanel.Visible = home;
            ShowActiveView();
        }

        // ============================================================
        // DESIGNER EVENT HANDLERS
        // ============================================================
        private void BtnBack_Click(object sender, EventArgs e)
        {
            if (Core?.CanGoBack == true) Core.GoBack();
        }

        private void BtnForward_Click(object sender, EventArgs e)
        {
            if (Core?.CanGoForward == true) Core.GoForward();
        }

        private void BtnReload_Click(object sender, EventArgs e)
        {
            if (isHomePage) RefreshHomeIfShown();
            else Core?.Reload();
        }

        private void BtnHome_Click(object sender, EventArgs e) => ShowHomePage();
        private void BtnNewTab_Click(object sender, EventArgs e) => ShowHomePage();
        private void BtnFav_Click(object sender, EventArgs e) => ToggleFavoriteCurrentPage();
        private void TabStrip_Resize(object sender, EventArgs e) => ResizeTabs();
        private void AddressHost_Click(object sender, EventArgs e) => txtAddress.Focus();

        private void TxtAddress_Enter(object sender, EventArgs e)
        {
            addressHost.FillColor = AddressFocus;
            addressHost.BorderColor = Accent;
            txtAddress.BackColor = AddressFocus;
            addressHost.Invalidate();
            BeginInvoke((Action)(() => txtAddress.SelectAll()));
        }

        private void TxtAddress_Leave(object sender, EventArgs e)
        {
            addressHost.FillColor = AddressIdle;
            addressHost.BorderColor = Color.Transparent;
            txtAddress.BackColor = AddressIdle;
            addressHost.Invalidate();
        }

        private void TxtAddress_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                string src = Core?.Source ?? "";
                txtAddress.Text = IsSpecialUri(src) ? "" : src;
                browser.Focus();
                return;
            }

            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;

            string input = txtAddress.Text.Trim();
            if (string.IsNullOrWhiteSpace(input)) return;

            try
            {
                string url = BuildNavigationUrl(input);
                if (isHomePage || activeTab == null) OpenInNewTab(url);
                else Core?.Navigate(url);
            }
            catch { }
            browser.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.L))
            {
                txtAddress.Focus();
                return true;
            }
            if (keyData == (Keys.Control | Keys.D))
            {
                ToggleFavoriteCurrentPage();
                return true;
            }
            if (keyData == Keys.F12)
            {
                OpenDevTools();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OpenDevTools()
        {
            try { Core?.OpenDevToolsWindow(); } catch { }
        }

        private static string BuildNavigationUrl(string input)
        {
            if (input.Contains("://")) return input;

            bool looksLikeHost = !input.Contains(" ") &&
                (input.Contains(".") || input.Contains(":") ||
                 input.StartsWith("localhost", StringComparison.OrdinalIgnoreCase));

            if (!looksLikeHost)
                return "https://www.google.com/search?q=" + Uri.EscapeDataString(input);

            string hostPart = input.Split('/')[0].Split(':')[0];
            return (IsPrivateHost(hostPart) ? "http://" : "https://") + input;
        }

        private static bool IsSpecialUri(string uri)
        {
            return string.IsNullOrEmpty(uri) ||
                   uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                   uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
        }

        // ============================================================
        // LOADING BAR
        // ============================================================
        private void StartLoading()
        {
            isLoading = true;
            finishTicks = 0;
            loadingBar.Width = 0;
            loadingBar.Visible = true;
            loadTimer.Start();
        }

        private void FinishLoading()
        {
            isLoading = false;
            loadingBar.Width = loadingTrack.Width;
            finishTicks = 8;
            loadTimer.Start();
        }

        private void LoadTimer_Tick(object sender, EventArgs e)
        {
            if (isLoading)
            {
                int target = (int)(loadingTrack.Width * 0.9);
                loadingBar.Width += Math.Max(1, (target - loadingBar.Width) / 25);
            }
            else if (--finishTicks <= 0)
            {
                loadingBar.Visible = false;
                loadTimer.Stop();
            }
        }

        // ============================================================
        // TABS
        // ============================================================
        private void RebuildTabs(bool navigate = true)
        {
            var old = tabs.ToList();
            foreach (var p in tabStrip.Controls.OfType<Panel>().ToList())
                tabStrip.Controls.Remove(p);
            tabs.Clear();

            foreach (var site in sites)
            {
                var tab = old.FirstOrDefault(t => t.Site == site);
                if (tab == null) tab = CreateTab(site);
                else tab.TabButton.Text = site.Name;
                tabs.Add(tab);
                tabStrip.Controls.Add(tab.TabContainer);
            }

            foreach (var gone in old.Where(t => !tabs.Contains(t)))
                DisposeTab(gone);

            if (tabStrip.Controls.Contains(btnNewTab))
                tabStrip.Controls.SetChildIndex(btnNewTab, tabStrip.Controls.Count - 1);

            ResizeTabs();

            if (sites.Count == 0)
            {
                activeTab = null;
                currentSite = null;
            }
            else if (!isHomePage)
            {
                var site = currentSite ?? sites[0];
                if (!sites.Contains(site)) site = sites[0];

                if (navigate)
                {
                    SetActiveTabBySite(site);
                }
                else
                {
                    currentSite = site;
                    activeTab = tabs.FirstOrDefault(t => t.Site == site);
                    foreach (var t in tabs) ApplyTabColors(t, false);
                }
            }
        }

        private void ResizeTabs()
        {
            if (tabs.Count == 0) return;
            int avail = tabStrip.ClientSize.Width - btnNewTab.Width - 24;
            int w = Math.Max(110, Math.Min(190, avail / tabs.Count - 4));

            foreach (var t in tabs)
            {
                t.TabContainer.Width = w;
                t.AccentBar.SetBounds(0, 0, w, 3);
                t.TabButton.SetBounds(0, 3, w - 28, 31);
                t.CloseButton.SetBounds(w - 28, 3, 28, 31);
            }
        }

        private TabItem CreateTab(SiteConfig site)
        {
            var container = new Panel
            {
                Width = 170,
                Height = 34,
                BackColor = TabInactive,
                Margin = new Padding(0, 0, 3, 0),
                Tag = site,
                Cursor = Cursors.Hand
            };

            var accent = new Panel { BackColor = Accent, Visible = false };

            var lbl = new Button
            {
                Text = site.Name,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = TabInactive,
                ForeColor = TextDark,
                Font = new Font("Segoe UI", 9f),
                Padding = new Padding(6, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            lbl.FlatAppearance.BorderSize = 0;
            lbl.FlatAppearance.MouseOverBackColor = Color.Transparent;
            lbl.FlatAppearance.MouseDownBackColor = Color.Transparent;

            var close = new Button
            {
                Text = "✕",
                FlatStyle = FlatStyle.Flat,
                BackColor = TabInactive,
                ForeColor = TextGray,
                Font = new Font("Segoe UI Symbol", 8f),
                Cursor = Cursors.Hand
            };
            close.FlatAppearance.BorderSize = 0;
            close.FlatAppearance.MouseOverBackColor = Color.Transparent;
            close.FlatAppearance.MouseDownBackColor = Color.Transparent;

            container.Controls.Add(accent);
            container.Controls.Add(lbl);
            container.Controls.Add(close);

            var tab = new TabItem
            {
                Site = site,
                TabButton = lbl,
                CloseButton = close,
                TabContainer = container,
                AccentBar = accent
            };

            lbl.Click += (s, ev) => SetActiveTabBySite(site);
            close.Click += (s, ev) => RemoveTab(site);

            var tabMenu = new ContextMenuStrip();
            tabMenu.Items.Add("Reload", null, (s, ev) => tab.View?.CoreWebView2?.Reload());
            tabMenu.Items.Add("Duplicate (open again)", null, (s, ev) => DuplicateSite(site));
            tabMenu.Items.Add("Close", null, (s, ev) => RemoveTab(site));
            lbl.ContextMenuStrip = tabMenu;

            foreach (Control c in new Control[] { container, lbl, close })
            {
                c.MouseEnter += (s, ev) => { if (tab != activeTab) ApplyTabColors(tab, true); };
                c.MouseLeave += (s, ev) => { if (tab != activeTab) ApplyTabColors(tab, false); };
            }

            return tab;
        }

        private void ApplyTabColors(TabItem t, bool hover)
        {
            bool active = t == activeTab;
            Color bg = active ? TabActive : (hover ? TabHover : TabInactive);
            t.TabContainer.BackColor = bg;
            t.TabButton.BackColor = bg;
            t.CloseButton.BackColor = bg;
            t.TabButton.ForeColor = TextDark;
            t.CloseButton.ForeColor = TextGray;
            t.AccentBar.Visible = active;
            t.TabButton.Font = new Font("Segoe UI", 9f, active ? FontStyle.Bold : FontStyle.Regular);
        }

        private void SetActiveTabBySite(SiteConfig site)
        {
            var tab = tabs.FirstOrDefault(t => t.Site == site);
            if (tab == null) return;

            activeTab = tab;
            currentSite = site;
            SetHomeMode(false);

            foreach (var t in tabs) ApplyTabColors(t, false);

            ActivateTabView(tab);
        }

        private void RemoveTab(SiteConfig site)
        {
            if (tabs.Count <= 1)
            {
                MessageBox.Show("Cannot close the last tab. Use ✕ on the window to exit.",
                    "Khmer Search", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var tab = tabs.FirstOrDefault(t => t.Site == site);
            if (tab == null) return;

            tabStrip.Controls.Remove(tab.TabContainer);
            tabs.Remove(tab);
            DisposeTab(tab);
            sites.Remove(site);
            SaveSites();
            ResizeTabs();

            if (activeTab == tab)
            {
                activeTab = null;
                var next = tabs.FirstOrDefault();
                if (next != null) SetActiveTabBySite(next.Site);
            }
            RefreshHomeIfShown();
        }

        // ============================================================
        // MULTI-TAB VIEWS
        // ============================================================
        private void ShowActiveView()
        {
            bool home = isHomePage || activeTab == null;
            browser.Visible = home;
            foreach (var t in tabs)
                if (t.View != null) t.View.Visible = !home && t == activeTab;
            SyncChrome();
        }

        private void SyncChrome()
        {
            isLoading = false;
            loadingBar.Visible = false;
            loadTimer.Stop();
            UpdateChrome();
        }

        private void UpdateChrome()
        {
            if (isHomePage || activeTab == null)
            {
                if (!txtAddress.Focused) txtAddress.Text = "";
                this.Text = "Khmer Search";
            }
            else
            {
                var core = activeTab.View?.CoreWebView2;
                string src = core?.Source ?? "";
                if (IsSpecialUri(src)) src = "";
                if (!txtAddress.Focused) txtAddress.Text = src;
                string t = core?.DocumentTitle;
                this.Text = string.IsNullOrWhiteSpace(t) ? "Khmer Search" : t + " - Khmer Search";
            }
            UpdateFavStar();
        }

        private async void ActivateTabView(TabItem tab)
        {
            if (env == null || tab == null) return;
            try
            {
                if (tab.View == null)
                {
                    if (tab.Creating) return;
                    tab.Creating = true;
                    try { await CreateTabViewAsync(tab); }
                    finally { tab.Creating = false; }
                }

                if (tab.View?.CoreWebView2 == null) return;

                if (!tab.Loaded)
                {
                    tab.Loaded = true;
                    tab.View.CoreWebView2.Navigate(tab.Site.Url);
                }
                ShowActiveView();
            }
            catch (Exception ex)
            {
                if (tabs.Contains(tab))
                    MessageBox.Show("Cannot open this site.\n\n" + ex.Message, "Khmer Search",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ============================================================
        // CREATE TAB VIEW (with full ad-block)
        // ============================================================
        private async Task CreateTabViewAsync(TabItem tab)
        {
            var view = new WV2
            {
                Dock = DockStyle.Fill,
                AllowExternalDrop = true,
                DefaultBackgroundColor = PageBg,
                Margin = new Padding(0)
            };
            viewHost.Controls.Add(view);
            tab.View = view;

            await view.EnsureCoreWebView2Async(env);
            var core = view.CoreWebView2;

            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;

            // ===== AD-BLOCK : network =====
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;

            // ===== AD-BLOCK : cosmetic (main document) =====
            if (adBlockEnabled)
                tab.AdScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(cosmeticAdBlockScript);

            // ===== AD-BLOCK : cosmetic (sub-frames / iframes) =====
            core.FrameCreated += async (s, e) =>
            {
                if (!adBlockEnabled) return;
                try { await e.Frame.ExecuteScriptAsync(cosmeticAdBlockScript); }
                catch { }
            };

            core.NavigationStarting += (s, e) => Tab_NavigationStarting(tab, e);
            core.NavigationCompleted += (s, e) => Tab_NavigationCompleted(tab, e);
            core.DocumentTitleChanged += (s, e) => { if (tab == activeTab && !isHomePage) UpdateChrome(); };
            core.SourceChanged += (s, e) => { if (tab == activeTab && !isHomePage) UpdateChrome(); };

            core.NewWindowRequested += (s, e) =>
            {
                if (e.IsUserInitiated && IsAuthUrl(e.Uri))
                {
                    var deferral = e.GetDeferral();
                    e.Handled = true;
                    OpenAuthPopup(e, deferral);
                    return;
                }

                e.Handled = true;
                if (adBlockEnabled && (!e.IsUserInitiated || IsBlockedUrl(e.Uri))) return;
                core.Navigate(e.Uri);
            };

            ApplyWebTheme();
        }

        private void DisposeTab(TabItem t)
        {
            try
            {
                if (t.View != null)
                {
                    viewHost.Controls.Remove(t.View);
                    t.View.Dispose();
                    t.View = null;
                }
            }
            catch { }
            try { t.TabContainer.Dispose(); } catch { }
        }

        private string UniqueSiteName(string name)
        {
            if (!sites.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) return name;
            string b = System.Text.RegularExpressions.Regex.Replace(name, @"\s*\(\d+\)$", "");
            for (int i = 2; ; i++)
            {
                string n = b + " (" + i + ")";
                if (!sites.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) return n;
            }
        }

        private void OpenInNewTab(string url, string name = null)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            if (string.IsNullOrWhiteSpace(name))
                name = Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host : url;

            var site = new SiteConfig { Name = UniqueSiteName(name), Url = url, Temp = true };
            sites.Add(site);
            RebuildTabs(false);
            SetActiveTabBySite(site);
        }

        private void DuplicateSite(SiteConfig src)
        {
            if (src == null) return;
            var copy = new SiteConfig { Name = UniqueSiteName(src.Name), Url = src.Url, Temp = true };
            sites.Add(copy);
            RebuildTabs(false);
            SetActiveTabBySite(copy);
        }

        private void OpenSiteFromHome(SiteConfig site)
        {
            var tab = tabs.FirstOrDefault(t => t.Site == site);
            if (tab != null && tab.Loaded)
                DuplicateSite(site);
            else
                SetActiveTabBySite(site);
        }

        // ============================================================
        // LOAD (with performance / anti-tracking flags)
        // ============================================================
        private async void Khmer_Search_Load(object sender, EventArgs e)
        {
            if (isInitialized) return;

            try
            {
                isInitialized = true;

                string userDataFolder = Path.Combine(DataFolder, "WebView2");
                Directory.CreateDirectory(userDataFolder);

                var options = new CoreWebView2EnvironmentOptions(
                    "--disable-features=msWebOOUI,msPdfOOUI,msSmartScreenProtection," +
                    "InterestFeedContentSuggestions,Translate,OptimizationHints," +
                    "AutofillServerCommunication,CalculateNativeWinOcclusion," +
                    "MediaRouter,OptimizationGuideModelDownloading " +
                    "--disable-background-networking " +
                    "--disable-component-update " +
                    "--disable-default-apps " +
                    "--disable-sync " +
                    "--no-first-run " +
                    "--no-default-browser-check " +
                    "--disable-domain-reliability " +
                    "--disable-client-side-phishing-detection " +
                    "--enable-features=NetworkServiceInProcess");

                env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
                await browser.EnsureCoreWebView2Async(env);

                var core = browser.CoreWebView2;

                core.Settings.IsPasswordAutosaveEnabled = false;
                core.Settings.IsGeneralAutofillEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsSwipeNavigationEnabled = false;

                core.WebMessageReceived += Browser_WebMessageReceived;

                ApplyWebTheme();

                ShowHomePage();
            }
            catch (Exception ex)
            {
                isInitialized = false;
                MessageBox.Show("Cannot load Khmer Search\n\n" + ex.Message,
                    "Khmer Search Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ============================================================
        // AD-BLOCK
        // ============================================================
        private async Task ApplyAdBlockScriptAsync()
        {
            foreach (var t in tabs.ToList())
            {
                var core = t.View?.CoreWebView2;
                if (core == null) continue;

                if (adBlockEnabled && t.AdScriptId == null)
                {
                    t.AdScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(cosmeticAdBlockScript);
                }
                else if (!adBlockEnabled && t.AdScriptId != null)
                {
                    core.RemoveScriptToExecuteOnDocumentCreated(t.AdScriptId);
                    t.AdScriptId = null;
                }
            }
        }

        private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            if (!adBlockEnabled) return;

            // never block the page itself
            if (e.ResourceContext == CoreWebView2WebResourceContext.Document) return;

            if (!IsBlockedUrl(e.Request.Uri)) return;

            try
            {
                e.Response = env.CreateWebResourceResponse(
                    null, 204, "No Content",
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                    "Access-Control-Allow-Headers: *");
            }
            catch { }
        }

        private static bool IsBlockedUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;

            string host = uri.Host;
            if (IsPrivateHost(host)) return false;

            string h = host;
            while (true)
            {
                if (blockedDomains.Contains(h)) return true;
                int dot = h.IndexOf('.');
                if (dot < 0) break;
                h = h.Substring(dot + 1);
            }

            string lower = url.ToLowerInvariant();
            foreach (var part in blockedUrlParts)
                if (lower.Contains(part)) return true;

            return false;
        }

        private static bool IsPrivateHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase))
                return true;

            if (IPAddress.TryParse(host, out var ip))
            {
                if (IPAddress.IsLoopback(ip)) return true;
                var b = ip.GetAddressBytes();
                if (b.Length == 4)
                {
                    if (b[0] == 10) return true;
                    if (b[0] == 192 && b[1] == 168) return true;
                    if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
                    if (b[0] == 169 && b[1] == 254) return true;
                }
            }
            return false;
        }

        // ============================================================
        // NAVIGATION EVENTS
        // ============================================================
        private void Tab_NavigationStarting(TabItem tab, CoreWebView2NavigationStartingEventArgs e)
        {
            if (!IsSpecialUri(e.Uri) && !changePageMode && e.IsUserInitiated &&
                !IsAuthUrl(e.Uri) &&
                Uri.TryCreate(tab.Site.Url, UriKind.Absolute, out var home) &&
                Uri.TryCreate(e.Uri, UriKind.Absolute, out var target) &&
                !string.Equals(home.Host, target.Host, StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                return;
            }

            if (tab == activeTab && !isHomePage) StartLoading();
        }

        private async void Tab_NavigationCompleted(TabItem tab, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (tab == activeTab && !isHomePage)
            {
                FinishLoading();
                UpdateFavStar();
            }

            _ = RefreshAccountStatusAsync(false);

            if (!e.IsSuccess || tab.View?.CoreWebView2 == null) return;

            try
            {
                string url = tab.View.CoreWebView2.Source ?? tab.Site.Url;
                var cred = FindCredential(tab.Site, url);
                if (cred == null) return;

                await FillCredentialsAsync(tab.View, cred.Username, cred.Password);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Auto-fill error: " + ex.Message);
            }
        }

        private async Task FillCredentialsAsync(WV2 view, string username, string password)
        {
            if (view?.CoreWebView2 == null) return;
            string script = fillScriptTemplate
                .Replace("__USER__", JsonSerializer.Serialize(username ?? ""))
                .Replace("__PASS__", JsonSerializer.Serialize(password ?? ""));
            await view.CoreWebView2.ExecuteScriptAsync(script);
        }

        // ============================================================
        // FAVORITES
        // ============================================================
        private static bool SameUrl(string a, string b)
        {
            return string.Equals((a ?? "").TrimEnd('/'), (b ?? "").TrimEnd('/'),
                StringComparison.OrdinalIgnoreCase);
        }

        private string CurrentRealUrl()
        {
            string s = Core?.Source;
            return IsSpecialUri(s) ? null : s;
        }

        private void UpdateFavStar()
        {
            string url = CurrentRealUrl();
            bool fav = url != null && favorites.Any(f => SameUrl(f.Url, url));
            btnFav.Text = fav ? "★" : "☆";
            btnFav.ForeColor = fav ? StarOn : TextGray;
            btnFav.Enabled = url != null;
        }

        private void ToggleFavoriteCurrentPage()
        {
            string url = CurrentRealUrl();
            if (url == null) return;

            var existing = favorites.FirstOrDefault(f => SameUrl(f.Url, url));
            if (existing != null)
            {
                favorites.Remove(existing);
            }
            else
            {
                string title = Core.DocumentTitle;
                if (string.IsNullOrWhiteSpace(title)) title = url;

                using (var dlg = new PromptForm("Add to Favorites", "Name:", title))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    favorites.Add(new FavoriteItem { Title = dlg.Value, Url = url });

                    if (!sites.Any(x => SameUrl(x.Url, url)))
                    {
                        if (activeTab != null && activeTab.Site.Temp)
                        {
                            activeTab.Site.Temp = false;
                            activeTab.Site.Name = dlg.Value;
                            activeTab.Site.Url = url;
                        }
                        else
                        {
                            sites.Add(new SiteConfig { Name = dlg.Value, Url = url });
                        }
                        SaveSites();
                        RebuildTabs(false);
                    }
                }
            }
            FavoritesChanged();
        }

        private void FavoritesChanged()
        {
            SaveFavorites();
            RebuildFavBar();
            UpdateFavStar();
            RefreshHomeIfShown();
        }

        private void RebuildFavBar()
        {
            favBar.SuspendLayout();

            foreach (Control c in favBar.Controls.Cast<Control>().ToList())
            {
                favBar.Controls.Remove(c);
                c.Dispose();
            }

            foreach (var fav in favorites.ToList())
            {
                var f = fav;
                var font = new Font("Segoe UI", 9f);
                int w = Math.Max(60, Math.Min(170, TextRenderer.MeasureText(f.Title ?? "", font).Width + 22));

                var btn = new Button
                {
                    Text = f.Title,
                    Width = w,
                    Height = 26,
                    Margin = new Padding(0, 0, 4, 0),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = BarBg,
                    ForeColor = TextDark,
                    Font = font,
                    AutoEllipsis = true,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = HoverBg;
                toolTip.SetToolTip(btn, f.Title + "\n" + f.Url);
                btn.Click += (s, ev) => OpenInNewTab(f.Url, f.Title);

                var cm = new ContextMenuStrip();
                cm.Items.Add("Open", null, (s, ev) => OpenInNewTab(f.Url, f.Title));
                cm.Items.Add("Rename…", null, (s, ev) => RenameFavorite(f));
                cm.Items.Add("Remove", null, (s, ev) => { favorites.Remove(f); FavoritesChanged(); });
                btn.ContextMenuStrip = cm;

                favBar.Controls.Add(btn);
            }

            favBar.Visible = showFavBar && favorites.Count > 0;
            favBar.ResumeLayout();
        }

        private void RenameFavorite(FavoriteItem f)
        {
            using (var dlg = new PromptForm("Rename Favorite", "Name:", f.Title))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                f.Title = dlg.Value;
                FavoritesChanged();
            }
        }

        private void ManageFavorites()
        {
            using (var dlg = new ManageFavoritesForm(favorites,
                url => OpenInNewTab(url),
                FavoritesChanged))
            {
                dlg.ShowDialog(this);
            }
        }

        private void LoadFavorites()
        {
            try
            {
                if (File.Exists(favoritesFile))
                {
                    favorites = JsonSerializer.Deserialize<List<FavoriteItem>>(
                        File.ReadAllText(favoritesFile)) ?? new List<FavoriteItem>();
                }
            }
            catch { favorites = new List<FavoriteItem>(); }
        }

        private void SaveFavorites()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(favoritesFile));
                File.WriteAllText(favoritesFile,
                    JsonSerializer.Serialize(favorites, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot save favorites:\n\n" + ex.Message, "Favorites",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ============================================================
        // MENU
        // ============================================================
        private async void BtnMenu_Click(object sender, EventArgs e)
        {
            await RefreshAccountStatusAsync(false);

            var menu = new ContextMenuStrip
            {
                Font = new Font("Segoe UI", 9.5f),
                BackColor = BarBg,
                ForeColor = TextDark
            };

            menu.Items.Add(new ToolStripMenuItem("⌂  Home page", null, (s, ev) => ShowHomePage()));
            menu.Items.Add(new ToolStripSeparator());

            var changePageItem = new ToolStripMenuItem(
                (changePageMode ? "✅ " : "⬜ ") + "Change Page mode (allow links to other sites)");
            changePageItem.Click += (s, ev) => changePageMode = !changePageMode;
            menu.Items.Add(changePageItem);

            var adBlockItem = new ToolStripMenuItem(
                (adBlockEnabled ? "✅ " : "⬜ ") + "Block ads & trackers (all sites, social media)");
            adBlockItem.Click += async (s, ev) =>
            {
                adBlockEnabled = !adBlockEnabled;
                await ApplyAdBlockScriptAsync();
                if (!isHomePage) Core?.Reload();
            };
            menu.Items.Add(adBlockItem);

            menu.Items.Add(new ToolStripMenuItem(
                darkMode ? "☀  Light mode" : "☾  Dark mode", null, (s, ev) => BtnTheme_Click(s, ev)));
            menu.Items.Add(new ToolStripMenuItem("🖼  Change home logo…", null, (s, ev) => ChooseLogo()));
            menu.Items.Add(new ToolStripMenuItem("🛠  Developer tools    F12", null, (s, ev) => OpenDevTools()));
            menu.Items.Add(new ToolStripSeparator());

            // ---- Connect accounts ----
            var acctMenu = new ToolStripMenuItem("👤 Connect accounts");
            foreach (var acc in accountDefs)
            {
                var a = acc;
                bool on = IsConnected(a);
                var item = new ToolStripMenuItem((on ? "✅ " : "⬜ ") + a.Name + (on ? "  (connected)" : ""));
                item.Click += (s, ev) => OpenAccount(a);
                item.DropDownItems.Add(new ToolStripMenuItem(on ? "Open account page" : "Sign in…", null, (s, ev) => OpenAccount(a)));
                var signOut = new ToolStripMenuItem("Sign out", null, async (s, ev) => await SignOutAccountAsync(a))
                { Enabled = on };
                item.DropDownItems.Add(signOut);
                acctMenu.DropDownItems.Add(item);
            }
            acctMenu.DropDownItems.Add(new ToolStripSeparator());
            acctMenu.DropDownItems.Add(new ToolStripMenuItem("🔄 Reload all tabs", null, (s, ev) => ReloadAllTabs()));
            acctMenu.DropDownItems.Add(new ToolStripMenuItem("🗑 Sign out of ALL accounts", null, async (s, ev) => await SignOutAllAsync()));
            menu.Items.Add(acctMenu);

            // Sites
            var sitesMenu = new ToolStripMenuItem("🧩 Sites");
            sitesMenu.DropDownItems.Add(new ToolStripMenuItem("➕ Add new site…", null, (s, ev) => AddOrEditSite(null)));
            sitesMenu.DropDownItems.Add(new ToolStripMenuItem("✏ Edit current site…", null, (s, ev) =>
            {
                if (currentSite != null) AddOrEditSite(currentSite);
            }));
            sitesMenu.DropDownItems.Add(new ToolStripMenuItem("⧉ Open current site again (new tab)", null, (s, ev) => DuplicateSite(currentSite)));
            sitesMenu.DropDownItems.Add(new ToolStripMenuItem("❌ Remove current site", null, (s, ev) => RemoveCurrentSite()));
            menu.Items.Add(sitesMenu);

            // Credentials
            var credMenu = new ToolStripMenuItem("🔑 Credentials");
            credMenu.DropDownItems.Add(new ToolStripMenuItem("✏ Enter / edit login", null, (s, ev) => ShowLoginPromptForCurrentSite(true)));
            credMenu.DropDownItems.Add(new ToolStripMenuItem("❌ Forget current site credentials", null, (s, ev) => ForgetCurrentCredentials()));
            credMenu.DropDownItems.Add(new ToolStripMenuItem("🗑 Forget ALL saved credentials", null, (s, ev) =>
            {
                if (savedCredentials.Count == 0) return;
                if (MessageBox.Show("Remove all saved credentials?", "Confirm",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    savedCredentials.Clear();
                    SaveCredentials();
                }
            }));
            menu.Items.Add(credMenu);

            // Favorites
            var favMenu = new ToolStripMenuItem("⭐ Favorites");
            string curUrl = CurrentRealUrl();
            bool isFav = curUrl != null && favorites.Any(f => SameUrl(f.Url, curUrl));
            var toggleFav = new ToolStripMenuItem(
                (isFav ? "★ Remove current page from Favorites" : "☆ Add current page to Favorites") + "    Ctrl+D",
                null, (s, ev) => ToggleFavoriteCurrentPage())
            { Enabled = curUrl != null };
            favMenu.DropDownItems.Add(toggleFav);

            var barItem = new ToolStripMenuItem((showFavBar ? "✅ " : "⬜ ") + "Show favorites bar");
            barItem.Click += (s, ev) => { showFavBar = !showFavBar; RebuildFavBar(); };
            favMenu.DropDownItems.Add(barItem);

            favMenu.DropDownItems.Add(new ToolStripMenuItem("🗂 Manage favorites…", null, (s, ev) => ManageFavorites()));
            favMenu.DropDownItems.Add(new ToolStripSeparator());

            if (favorites.Count == 0)
            {
                favMenu.DropDownItems.Add(new ToolStripMenuItem("(No favorites yet)") { Enabled = false });
            }
            else
            {
                foreach (var fav in favorites.ToList())
                {
                    var f = fav;
                    var item = new ToolStripMenuItem(f.Title) { ToolTipText = f.Url };
                    item.Click += (s, ev) => OpenInNewTab(f.Url, f.Title);
                    item.DropDownItems.Add(new ToolStripMenuItem("✏ Rename…", null, (s, ev) => RenameFavorite(f)));
                    item.DropDownItems.Add(new ToolStripMenuItem("❌ Remove", null, (s, ev) =>
                    {
                        favorites.Remove(f);
                        FavoritesChanged();
                    }));
                    favMenu.DropDownItems.Add(item);
                }
            }
            menu.Items.Add(favMenu);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("🔄 Refresh", null, (s, ev) => BtnReload_Click(s, ev)));
            menu.Items.Add(new ToolStripMenuItem("⬅ Back", null, (s, ev) => BtnBack_Click(s, ev)));
            menu.Items.Add(new ToolStripMenuItem("➡ Forward", null, (s, ev) => BtnForward_Click(s, ev)));

            menu.Show(btnMenu, new Point(-300, btnMenu.Height));
        }

        // ============================================================
        // SITES CRUD
        // ============================================================
        private void AddOrEditSite(SiteConfig existing)
        {
            using (var dlg = new SiteEditForm(existing?.Name ?? "", existing?.Url ?? ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (existing == null)
                {
                    sites.Add(new SiteConfig { Name = dlg.SiteName, Url = dlg.SiteUrl });
                }
                else
                {
                    bool urlChanged = !SameUrl(existing.Url, dlg.SiteUrl);
                    existing.Name = dlg.SiteName;
                    existing.Url = dlg.SiteUrl;
                    var et = tabs.FirstOrDefault(t => t.Site == existing);
                    if (et != null && urlChanged) et.Loaded = false;
                }

                SaveSites();
                RebuildTabs();

                if (existing != null && tabs.Any(t => t.Site == existing))
                    SetActiveTabBySite(existing);
                else if (sites.Count > 0)
                    SetActiveTabBySite(sites[sites.Count - 1]);
            }
        }

        private void RemoveCurrentSite()
        {
            if (currentSite == null) return;
            if (MessageBox.Show($"Remove site \"{currentSite.Name}\" from the tabs?",
                "Confirm remove", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            RemoveTab(currentSite);
        }

        private void LoadSites()
        {
            try
            {
                if (File.Exists(sitesFile))
                {
                    string json = File.ReadAllText(sitesFile);
                    sites = JsonSerializer.Deserialize<List<SiteConfig>>(json) ?? new List<SiteConfig>();
                }
            }
            catch { sites = new List<SiteConfig>(); }

            if (sites.Count == 0)
            {
                sites = new List<SiteConfig>
                {
                    new SiteConfig { Name = "YouTube",  Url = "https://www.youtube.com/" },
                    new SiteConfig { Name = "Facebook", Url = "https://www.facebook.com/" },
                    new SiteConfig { Name = "TikTok",   Url = "https://www.tiktok.com/" }
                };
                SaveSites();
            }
        }

        private void SaveSites()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(sitesFile));
                File.WriteAllText(sitesFile,
                    JsonSerializer.Serialize(sites.Where(x => !x.Temp).ToList(), new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot save sites config:\n\n" + ex.Message, "Sites",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ============================================================
        // CREDENTIAL HELPERS
        // ============================================================
        private Credential FindCredential(SiteConfig site, string pageUrl)
        {
            if (site == null) return null;
            string baseUrl = site.Url.TrimEnd('/');

            var cred = savedCredentials.FirstOrDefault(c =>
                c.Url != null && c.Url.TrimEnd('/') == baseUrl);
            if (cred == null) return null;

            if (Uri.TryCreate(cred.Url, UriKind.Absolute, out var saved) &&
                Uri.TryCreate(pageUrl, UriKind.Absolute, out var page) &&
                !string.Equals(saved.Host, page.Host, StringComparison.OrdinalIgnoreCase))
                return null;

            return cred;
        }

        private void LoadCredentials()
        {
            try
            {
                if (File.Exists(credFile))
                {
                    savedCredentials = JsonSerializer.Deserialize<List<Credential>>(
                        File.ReadAllText(credFile)) ?? new List<Credential>();
                }
            }
            catch { savedCredentials = new List<Credential>(); }
        }

        private void SaveCredentials()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(credFile));
                File.WriteAllText(credFile,
                    JsonSerializer.Serialize(savedCredentials, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot save credentials:\n\n" + ex.Message, "Credentials",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void ShowLoginPromptForCurrentSite(bool forceEdit)
        {
            if (currentSite == null) return;
            var existing = FindCredential(currentSite, currentSite.Url);
            if (!forceEdit && existing != null) return;

            using (var dlg = new LoginPromptForm(currentSite.Name,
                existing?.Username ?? "", existing?.Password ?? ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                savedCredentials.RemoveAll(c =>
                    c.Url != null && c.Url.TrimEnd('/') == currentSite.Url.TrimEnd('/'));

                if (dlg.RememberMe)
                {
                    savedCredentials.Add(new Credential
                    {
                        Url = currentSite.Url,
                        Username = dlg.Username,
                        Password = dlg.Password
                    });
                }

                SaveCredentials();

                try { await FillCredentialsAsync(CurrentView, dlg.Username, dlg.Password); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Apply creds error: " + ex.Message); }
            }
        }

        private void ForgetCurrentCredentials()
        {
            if (currentSite == null) return;
            int removed = savedCredentials.RemoveAll(c =>
                c.Url != null && c.Url.TrimEnd('/') == currentSite.Url.TrimEnd('/'));
            SaveCredentials();
            MessageBox.Show(removed > 0
                ? "Saved credentials for this site were removed."
                : "No saved credentials for this site.",
                "Credentials", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ================================================================
    // FAVORITE MODEL
    // ================================================================
    public class FavoriteItem
    {
        public string Title { get; set; }
        public string Url { get; set; }
    }

    // ================================================================
    // AUTH POP-UP WINDOW
    // ================================================================
    public class AuthPopupForm : Form
    {
        private readonly WV2 view;
        public CoreWebView2 Core => view.CoreWebView2;

        public AuthPopupForm()
        {
            Text = "Sign in";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 700);
            ShowIcon = false;
            ShowInTaskbar = false;

            view = new WV2 { Dock = DockStyle.Fill };
            Controls.Add(view);
        }

        public async Task InitAsync(CoreWebView2Environment env)
        {
            await view.EnsureCoreWebView2Async(env);
            var core = view.CoreWebView2;

            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsStatusBarEnabled = false;

            core.WindowCloseRequested += (s, e) => Close();
            core.DocumentTitleChanged += (s, e) =>
            {
                string t = core.DocumentTitle;
                Text = string.IsNullOrWhiteSpace(t) ? "Sign in" : t;
            };
        }
    }

    // ================================================================
    // ROUNDED PANEL
    // ================================================================
    public class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; } = 16;
        public Color FillColor { get; set; } = Color.FromArgb(241, 243, 244);
        public Color BorderColor { get; set; } = Color.Transparent;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            int d = Math.Max(2, CornerRadius * 2);
            using (var path = new GraphicsPath())
            {
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();

                using (var brush = new SolidBrush(FillColor))
                    e.Graphics.FillPath(brush, path);

                if (BorderColor != Color.Transparent)
                    using (var pen = new Pen(BorderColor, 1.5f))
                        e.Graphics.DrawPath(pen, path);
            }
        }
    }

    // ================================================================
    // SMALL TEXT PROMPT DIALOG
    // ================================================================
    public class PromptForm : Form
    {
        public string Value { get; private set; }

        public PromptForm(string title, string label, string initial)
        {
            this.Text = title;
            this.Font = new Font("Segoe UI", 9F);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(400, 110);

            var lbl = new Label { Text = label, Location = new Point(15, 20), AutoSize = true };
            var txt = new TextBox { Location = new Point(70, 17), Width = 315, Text = initial };
            var btnOK = new Button { Text = "Save", Location = new Point(205, 65), Width = 85, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(300, 65), Width = 85, DialogResult = DialogResult.Cancel };

            btnOK.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txt.Text))
                {
                    this.DialogResult = DialogResult.None;
                    return;
                }
                Value = txt.Text.Trim();
            };

            this.Controls.Add(lbl);
            this.Controls.Add(txt);
            this.Controls.Add(btnOK);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnOK;
            this.CancelButton = btnCancel;
            this.Shown += (s, e) => { txt.Focus(); txt.SelectAll(); };
        }
    }

    // ================================================================
    // MANAGE FAVORITES DIALOG
    // ================================================================
    public class ManageFavoritesForm : Form
    {
        private readonly List<FavoriteItem> items;
        private readonly Action<string> openUrl;
        private readonly Action changed;
        private readonly ListBox list;

        public ManageFavoritesForm(List<FavoriteItem> items, Action<string> openUrl, Action changed)
        {
            this.items = items;
            this.openUrl = openUrl;
            this.changed = changed;

            this.Text = "Manage Favorites";
            this.Font = new Font("Segoe UI", 9F);
            this.StartPosition = FormStartPosition.CenterParent;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(560, 360);
            this.MinimumSize = new Size(480, 300);

            list = new ListBox
            {
                Location = new Point(12, 12),
                Size = new Size(420, 336),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                HorizontalScrollbar = true,
                IntegralHeight = false
            };

            Button Make(string text, int y, EventHandler h)
            {
                var b = new Button
                {
                    Text = text,
                    Location = new Point(444, y),
                    Size = new Size(104, 30),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right
                };
                b.Click += h;
                return b;
            }

            var btnOpen = Make("Open", 12, (s, e) =>
            {
                var f = Selected();
                if (f == null) return;
                openUrl(f.Url);
                this.Close();
            });
            var btnRename = Make("Rename…", 48, (s, e) => RenameSelected());
            var btnRemove = Make("Remove", 84, (s, e) => RemoveSelected());
            var btnUp = Make("▲ Move up", 130, (s, e) => Move(-1));
            var btnDown = Make("▼ Move down", 166, (s, e) => Move(1));
            var btnClose = Make("Close", 318, (s, e) => this.Close());
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            list.DoubleClick += (s, e) =>
            {
                var f = Selected();
                if (f == null) return;
                openUrl(f.Url);
                this.Close();
            };

            this.Controls.Add(list);
            foreach (var b in new[] { btnOpen, btnRename, btnRemove, btnUp, btnDown, btnClose })
                this.Controls.Add(b);
            this.CancelButton = btnClose;

            Refill(-1);
        }

        private FavoriteItem Selected()
        {
            int i = list.SelectedIndex;
            return (i >= 0 && i < items.Count) ? items[i] : null;
        }

        private void Refill(int select)
        {
            list.Items.Clear();
            foreach (var f in items)
                list.Items.Add(f.Title + "   —   " + f.Url);
            if (select >= 0 && select < list.Items.Count) list.SelectedIndex = select;
        }

        private void RenameSelected()
        {
            var f = Selected();
            if (f == null) return;
            int idx = list.SelectedIndex;
            using (var dlg = new PromptForm("Rename Favorite", "Name:", f.Title))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                f.Title = dlg.Value;
            }
            changed();
            Refill(idx);
        }

        private void RemoveSelected()
        {
            var f = Selected();
            if (f == null) return;
            int idx = list.SelectedIndex;
            items.Remove(f);
            changed();
            Refill(Math.Min(idx, items.Count - 1));
        }

        private void Move(int delta)
        {
            int i = list.SelectedIndex;
            int j = i + delta;
            if (i < 0 || j < 0 || j >= items.Count) return;
            var tmp = items[i];
            items[i] = items[j];
            items[j] = tmp;
            changed();
            Refill(j);
        }
    }

    // ================================================================
    // SITE EDIT DIALOG
    // ================================================================
    public class SiteEditForm : Form
    {
        public string SiteName { get; private set; }
        public string SiteUrl { get; private set; }

        public SiteEditForm(string initialName, string initialUrl)
        {
            this.Text = string.IsNullOrEmpty(initialName) ? "Add Site" : "Edit Site";
            this.Font = new Font("Segoe UI", 9F);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(420, 150);

            var lblName = new Label { Text = "Name:", Location = new Point(15, 20), AutoSize = true };
            var txtName = new TextBox { Location = new Point(100, 17), Width = 300, Text = initialName };

            var lblUrl = new Label { Text = "URL:", Location = new Point(15, 55), AutoSize = true };
            var txtUrl = new TextBox { Location = new Point(100, 52), Width = 300, Text = initialUrl };

            var btnOK = new Button { Text = "Save", Location = new Point(220, 105), Width = 85, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(315, 105), Width = 85, DialogResult = DialogResult.Cancel };

            btnOK.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtUrl.Text))
                {
                    MessageBox.Show("Please fill in both Name and URL.", "Sites",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                    return;
                }
                SiteName = txtName.Text.Trim();
                SiteUrl = txtUrl.Text.Trim();
            };

            this.Controls.Add(lblName);
            this.Controls.Add(txtName);
            this.Controls.Add(lblUrl);
            this.Controls.Add(txtUrl);
            this.Controls.Add(btnOK);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnOK;
            this.CancelButton = btnCancel;
        }
    }

    // ================================================================
    // LOGIN PROMPT DIALOG
    // ================================================================
    public class LoginPromptForm : Form
    {
        public string Username { get; private set; }
        public string Password { get; private set; }
        public bool RememberMe { get; private set; }

        public LoginPromptForm(string siteName, string initialUser, string initialPass)
        {
            this.Text = "Login for " + siteName;
            this.Font = new Font("Segoe UI", 9F);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowIcon = false;
            this.ShowInTaskbar = false;
            this.ClientSize = new Size(360, 190);

            var lblUser = new Label { Text = "Username:", Location = new Point(15, 20), AutoSize = true };
            var txtUser = new TextBox { Location = new Point(100, 17), Width = 240, Text = initialUser };

            var lblPass = new Label { Text = "Password:", Location = new Point(15, 55), AutoSize = true };
            var txtPass = new TextBox { Location = new Point(100, 52), Width = 240, Text = initialPass, UseSystemPasswordChar = true };

            var chkShow = new CheckBox { Text = "Show password", Location = new Point(100, 80), AutoSize = true };
            chkShow.CheckedChanged += (s, e) => txtPass.UseSystemPasswordChar = !chkShow.Checked;

            var chkRemember = new CheckBox
            {
                Text = "Remember me (save username & password)",
                Location = new Point(15, 108),
                AutoSize = true,
                Checked = !string.IsNullOrEmpty(initialUser)
            };

            var btnOK = new Button { Text = "Save / Login", Location = new Point(160, 145), Width = 90, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Location = new Point(258, 145), Width = 85, DialogResult = DialogResult.Cancel };

            btnOK.Click += (s, e) =>
            {
                Username = txtUser.Text.Trim();
                Password = txtPass.Text;
                RememberMe = chkRemember.Checked;
            };

            this.Controls.Add(lblUser);
            this.Controls.Add(txtUser);
            this.Controls.Add(lblPass);
            this.Controls.Add(txtPass);
            this.Controls.Add(chkShow);
            this.Controls.Add(chkRemember);
            this.Controls.Add(btnOK);
            this.Controls.Add(btnCancel);
            this.AcceptButton = btnOK;
            this.CancelButton = btnCancel;
        }
    }
}