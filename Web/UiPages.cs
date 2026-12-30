using System.Net;

namespace ProjectPulse.Processor.Web;

public static class UiPages
{
    public static string LandingPage(string? versionValue, string? environmentValue, string? roleValue)
    {
        var version = WebUtility.HtmlEncode(versionValue ?? "0.0.0");
        var environment = WebUtility.HtmlEncode(environmentValue ?? "UNKNOWN");
        var role = WebUtility.HtmlEncode(roleValue ?? "RTA");

        return $$"""
<!doctype html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <meta name="color-scheme" content="dark" />
    <title>Project Pulse</title>
    <style>
        :root {
            --cyan: #19ddff;
            --blue: #3478ff;
            --violet: #8a4dff;
            --text: #d7e6ff;
            --muted: #6f86a8;
            --green: #39ff9a;
            --red: #ff4d6d;
            --amber: #ffc857;
        }
        * { box-sizing: border-box; }
        html, body {
            width: 100%;
            height: 100%;
            margin: 0;
            overflow: hidden;
            background: #000;
            color: var(--text);
            font-family: Inter, ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif;
        }
        body::before {
            content: "";
            position: fixed;
            inset: -35%;
            pointer-events: none;
            background:
                radial-gradient(circle at 50% 44%, rgba(25, 221, 255, .08), transparent 28%),
                radial-gradient(circle at 56% 48%, rgba(138, 77, 255, .07), transparent 34%);
            animation: atmosphere 8s ease-in-out infinite alternate;
        }
        .grid {
            position: fixed;
            inset: 0;
            opacity: .10;
            background-image:
                linear-gradient(rgba(74, 121, 255, .18) 1px, transparent 1px),
                linear-gradient(90deg, rgba(74, 121, 255, .18) 1px, transparent 1px);
            background-size: 72px 72px;
            mask-image: radial-gradient(circle at center, #000 0%, transparent 72%);
            pointer-events: none;
        }
        .shell {
            position: relative;
            width: 100%;
            height: 100%;
            display: grid;
            place-items: center;
            padding: 4vh 4vw;
        }
        .hero {
            width: min(980px, 72vw);
            max-height: 68vh;
            display: flex;
            align-items: center;
            justify-content: center;
            transform: translateY(3vh);
        }
        .logo-wrap {
            position: relative;
            width: 100%;
            animation: float 6s ease-in-out infinite;
        }
        .logo-wrap::before {
            content: "";
            position: absolute;
            inset: 18% 16% 12%;
            z-index: -1;
            background: radial-gradient(
                ellipse at center,
                rgba(20, 213, 255, .18) 0%,
                rgba(64, 99, 255, .09) 40%,
                rgba(137, 65, 255, .06) 58%,
                transparent 76%
            );
            filter: blur(28px);
            animation: glow 3.2s ease-in-out infinite alternate;
        }
        .logo {
            display: block;
            width: 100%;
            max-height: 68vh;
            height: auto;
            object-fit: contain;
            filter: drop-shadow(0 0 18px rgba(41, 197, 255, .13));
            user-select: none;
            -webkit-user-drag: none;
        }
        .status-panel {
            position: fixed;
            top: 24px;
            right: 28px;
            z-index: 20;
            min-width: 390px;
            padding: 16px 18px;
            border: 1px solid rgba(25, 221, 255, .16);
            border-radius: 8px;
            background: rgba(0, 0, 0, .52);
            backdrop-filter: blur(10px);
            box-shadow: 0 0 30px rgba(25, 221, 255, .05), inset 0 0 25px rgba(25, 221, 255, .025);
            font-family: "Courier New", Consolas, monospace;
            font-size: 12px;
            line-height: 1.85;
            color: #8098ba;
        }
        .status-title {
            margin-bottom: 8px;
            color: #d7e6ff;
            font-weight: 700;
            letter-spacing: .18em;
            text-transform: uppercase;
        }
        .status-row { white-space: nowrap; }
        .status-label { color: #8098ba; }
        .connected { color: var(--green); text-shadow: 0 0 9px rgba(57, 255, 154, .68); }
        .disconnected { color: var(--red); text-shadow: 0 0 9px rgba(255, 77, 109, .62); }
        .checking { color: var(--amber); text-shadow: 0 0 8px rgba(255, 200, 87, .35); }
        .last-check {
            margin-top: 8px;
            padding-top: 7px;
            border-top: 1px solid rgba(111, 134, 168, .14);
            color: #526783;
            font-size: 10px;
            letter-spacing: .08em;
        }
        .requests-button {
            display: flex;
            justify-content: center;
            margin-top: 14px;
            padding: 9px 12px;
            border: 1px solid rgba(25, 221, 255, .28);
            border-radius: 6px;
            background: rgba(25, 221, 255, .08);
            color: #d7e6ff;
            font: 700 11px/1.4 "Courier New", Consolas, monospace;
            letter-spacing: .12em;
            text-decoration: none;
            text-transform: uppercase;
            transition: background .15s ease, border-color .15s ease;
        }
        .requests-button:hover, .requests-button:focus-visible {
            border-color: rgba(25, 221, 255, .65);
            background: rgba(25, 221, 255, .16);
            outline: none;
        }
        .version {
            position: fixed;
            left: 24px;
            bottom: 19px;
            z-index: 5;
            display: flex;
            align-items: center;
            gap: 10px;
            color: var(--muted);
            font-size: 11px;
            font-weight: 600;
            letter-spacing: .16em;
            text-transform: uppercase;
            user-select: none;
        }
        .version .dot {
            width: 6px;
            height: 6px;
            border-radius: 50%;
            background: var(--cyan);
            box-shadow: 0 0 12px rgba(25, 221, 255, .95);
            animation: blink 2.1s ease-in-out infinite;
        }
        .scanline {
            position: fixed;
            left: 0;
            right: 0;
            height: 1px;
            top: -2px;
            background: linear-gradient(90deg, transparent 10%, rgba(25, 221, 255, .22), rgba(138, 77, 255, .18), transparent 90%);
            box-shadow: 0 0 8px rgba(25, 221, 255, .14);
            animation: scan 8s linear infinite;
            pointer-events: none;
        }
        @keyframes float {
            0%, 100% { transform: translateY(0) scale(1); }
            50% { transform: translateY(-8px) scale(1.003); }
        }
        @keyframes glow {
            from { opacity: .72; transform: scale(.98); }
            to { opacity: 1; transform: scale(1.035); }
        }
        @keyframes blink {
            0%, 100% { opacity: .62; }
            50% { opacity: 1; }
        }
        @keyframes scan {
            from { transform: translateY(0); opacity: 0; }
            8% { opacity: 1; }
            92% { opacity: 1; }
            to { transform: translateY(100vh); opacity: 0; }
        }
        @keyframes atmosphere {
            from { transform: scale(1) rotate(0deg); opacity: .82; }
            to { transform: scale(1.06) rotate(.8deg); opacity: 1; }
        }
        @media (max-width: 700px) {
            .hero { width: min(1100px, 96vw); }
            .version { left: 16px; bottom: 14px; font-size: 9px; }
            .status-panel { top: 12px; right: 12px; left: 12px; min-width: 0; font-size: 10px; }
        }
        @media (prefers-reduced-motion: reduce) {
            *, *::before, *::after { animation: none !important; }
        }
    </style>
</head>
<body>
    <div class="grid" aria-hidden="true"></div>
    <div class="scanline" aria-hidden="true"></div>

    <div class="status-panel">
        <div class="status-title">SYSTEM STATUS</div>
        <div class="status-row">
            <span class="status-label">Checking Claims API / SQL..... </span>
            <span id="appApi" class="checking">&lt;CHECKING...&gt;</span>
        </div>
        <div class="status-row">
            <span class="status-label">Checking APIM / Backend....... </span>
            <span id="apim" class="checking">&lt;CHECKING...&gt;</span>
        </div>
        <div class="status-row">
            <span class="status-label">Checking Service Bus.......... </span>
            <span id="serviceBus" class="checking">&lt;CHECKING...&gt;</span>
        </div>
        <div class="last-check" id="lastCheck">LAST CHECK: awaiting first health probe</div>
        <a class="requests-button" href="/requests.html">View request history</a>
    </div>

    <main class="shell">
        <section class="hero" aria-label="Project Pulse">
            <div class="logo-wrap">
                <img class="logo" src="https://raw.githubusercontent.com/mialtamo/Project-Pulse/main/Assets/project-pulse-logo.png" alt="Project Pulse" />
            </div>
        </section>
    </main>

    <div class="version" aria-label="Project Pulse version {{version}}, environment {{environment}}, role {{role}}">
        <span class="dot" aria-hidden="true"></span>
        <span>Project Pulse&nbsp;&nbsp;v{{version}}&nbsp;&nbsp;•&nbsp;&nbsp;{{environment}}&nbsp;&nbsp;•&nbsp;&nbsp;{{role}}</span>
    </div>

    <script>
        function setStatus(id, connected) {
            const element = document.getElementById(id);
            if (connected) {
                element.className = 'connected';
                element.textContent = '<CONNECTED>';
            } else {
                element.className = 'disconnected';
                element.textContent = '<DISCONNECTED>';
            }
        }

        function setChecking() {
            for (const id of ['appApi', 'apim', 'serviceBus']) {
                const element = document.getElementById(id);
                element.className = 'checking';
                element.textContent = '<CHECKING...>';
            }
        }

        async function checkPulseHealth() {
            setChecking();
            try {
                const response = await fetch('/pulse-health', { method: 'GET', cache: 'no-store' });
                if (!response.ok) throw new Error('Health endpoint returned ' + response.status);
                const data = await response.json();
                setStatus('appApi', data.appApi);
                setStatus('apim', data.apim);
                setStatus('serviceBus', data.serviceBus);
                document.getElementById('lastCheck').textContent = 'LAST CHECK: ' + new Date().toLocaleTimeString();
            } catch {
                setStatus('appApi', false);
                setStatus('apim', false);
                setStatus('serviceBus', false);
                document.getElementById('lastCheck').textContent =
                    'LAST CHECK: ' + new Date().toLocaleTimeString() + ' | HEALTH ENDPOINT UNAVAILABLE';
            }
        }

        checkPulseHealth();
        setInterval(checkPulseHealth, 5000);
    </script>
</body>
</html>
""";
    }

    public static string RequestHistoryPageFor(
        string? signedInUser,
        bool canManuallyPoll,
        string? buildVersion,
        string? environmentValue,
        string? roleValue)
    {
        var displayName = string.IsNullOrWhiteSpace(signedInUser) ? "Signed-in user" : signedInUser;
        var version = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(buildVersion) ? "unknown" : buildVersion);
        var environment = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(environmentValue) ? "UNKNOWN" : environmentValue);
        var role = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(roleValue) ? "UNKNOWN" : roleValue);
        var pollControls = canManuallyPoll
            ? "<div class=\"admin-actions\"><button id=\"pollNowButton\" type=\"button\" onclick=\"requestPoll()\">Poll now</button><span id=\"pollStatus\" class=\"muted\" role=\"status\" aria-live=\"polite\"></span><button id=\"serviceBusTestButton\" type=\"button\" onclick=\"testServiceBus()\">Test Service Bus</button><span id=\"serviceBusTestStatus\" class=\"muted\" role=\"status\" aria-live=\"polite\"></span></div>"
            : string.Empty;

        return RequestHistoryPage
            .Replace("{{SIGNED_IN_USER}}", WebUtility.HtmlEncode(displayName), StringComparison.Ordinal)
            .Replace("{{POLL_CONTROL}}", pollControls, StringComparison.Ordinal)
            .Replace("{{BUILD_VERSION}}", version, StringComparison.Ordinal)
            .Replace("{{ENVIRONMENT}}", environment, StringComparison.Ordinal)
            .Replace("{{ROLE}}", role, StringComparison.Ordinal);
    }

    private const string RequestHistoryPage = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Project Pulse Requests</title>
<style>
:root{
  color-scheme:dark;
  --bg:#05070b;--panel:#0b111a;--panel2:#0f1722;--border:#1c2a3a;
  --text:#e5eefc;--muted:#8295ad;--cyan:#19ddff;--green:#54e39b;
  --amber:#ffc857;--red:#ff627d;--blue:#68a4ff;--purple:#b58cff
}
*{box-sizing:border-box}
body{margin:0;background:linear-gradient(180deg,#05070b,#07101a 55%,#05070b);color:var(--text);font-family:Inter,Segoe UI,system-ui,sans-serif}
header{position:sticky;top:0;z-index:10;padding:18px 24px;border-bottom:1px solid var(--border);background:rgba(5,7,11,.92);backdrop-filter:blur(10px);display:flex;justify-content:space-between;align-items:center;gap:16px}
h1{margin:0;font-size:19px;letter-spacing:.08em}.sub{color:var(--muted);font-size:12px;margin-top:4px}
.header-actions{display:flex;align-items:center;justify-content:flex-end;gap:16px;flex-wrap:wrap}
.signed-in-user{color:var(--muted);font-size:12px}
.signed-in-user strong{color:var(--text);font-weight:600}
.build-version{display:inline-flex;align-items:center;padding:6px 9px;border:1px solid rgba(25,221,255,.35);border-radius:999px;background:rgba(25,221,255,.08);color:var(--cyan);font-size:11px;font-weight:700;letter-spacing:.04em;white-space:nowrap}
.sign-out{padding:7px 10px;border:1px solid var(--border);border-radius:7px;background:var(--panel2)}
.sign-out:hover,.sign-out:focus-visible{border-color:var(--cyan);outline:none}
a{color:var(--cyan);text-decoration:none}
main{padding:20px 24px 40px;max-width:1800px;margin:0 auto}
.toolbar{display:grid;grid-template-columns:minmax(240px,1fr) repeat(8,auto);gap:10px;align-items:center;margin-bottom:14px}
.admin-actions{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
.admin-actions .muted{font-size:12px}
.refresh-control{display:flex;align-items:center;gap:8px;color:var(--muted);font-size:12px;white-space:nowrap}
.history-cleanup{display:flex;align-items:center;gap:9px;flex-wrap:wrap;margin:0 0 14px;padding:10px 12px;border:1px solid #3c2930;border-radius:9px;background:#120d12}
.history-cleanup label{font-size:12px;color:var(--muted)}
.history-cleanup select,.history-cleanup button{border:1px solid #49313a;border-radius:6px;background:#100f16;color:var(--text);padding:7px 9px;font:inherit}
.history-cleanup button{color:#ff9aaa}
.history-cleanup button:hover,.history-cleanup button:focus-visible{border-color:var(--red);outline:none}
.history-cleanup button:disabled{opacity:.55;cursor:wait}
.history-cleanup-status{font-size:12px;color:var(--muted)}
.history-auto-cleanup{display:flex;align-items:center;gap:12px;flex-wrap:wrap;margin:0 0 14px;padding:12px;border:1px solid var(--border);border-radius:9px;background:var(--panel)}
.history-auto-cleanup-title{font-size:13px;font-weight:700}
.history-auto-cleanup label{font-size:12px;color:var(--muted)}
.history-auto-cleanup .auto-cleanup-toggle{display:flex;align-items:center;gap:8px;color:var(--text)}
.history-auto-cleanup input[type=number]{width:88px;border:1px solid var(--border);border-radius:6px;background:var(--panel2);color:var(--text);padding:7px;font:inherit}
.history-auto-cleanup button{border:1px solid #31516a;border-radius:6px;background:var(--panel2);color:var(--cyan);padding:7px 10px;font:inherit}
.history-auto-cleanup button:disabled{opacity:.55;cursor:wait}
.history-auto-cleanup-note{flex:1 1 100%;font-size:12px;color:var(--muted)}
.history-auto-cleanup-status{font-size:12px;color:var(--muted)}
.history-cleanup-progress{display:flex;align-items:center;gap:10px;flex:1 1 100%;min-width:220px}
.history-cleanup-progress[hidden]{display:none}
.history-cleanup-progress progress{width:min(520px,100%);height:10px;accent-color:var(--cyan)}
.history-cleanup-progress progress::-webkit-progress-bar{background:#1b2532;border-radius:999px}
.history-cleanup-progress progress::-webkit-progress-value{background:linear-gradient(90deg,var(--blue),var(--cyan));border-radius:999px}
.history-cleanup-progress progress::-moz-progress-bar{background:linear-gradient(90deg,var(--blue),var(--cyan));border-radius:999px}
input,select,button{background:#0b1520;border:1px solid #24405a;color:var(--text);padding:9px 11px;border-radius:7px}
.load-more-wrap{display:flex;justify-content:center;padding:14px 0}
.load-more-wrap button[hidden]{display:none}
button{cursor:pointer}.muted{color:var(--muted)}
.summary{display:flex;gap:10px;flex-wrap:wrap;margin:0 0 14px}
.docmp-probes{margin:0 0 16px;padding:14px;border:1px solid #875126;border-radius:10px;background:#17110c;color:#ffad66}
.docmp-probes h2{margin:0;font-size:14px;color:#ffad66}
.docmp-probes-header{display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap}
.docmp-probes-toggle{font-size:12px;font-weight:600;padding:6px 10px;background:#21160d;color:#ffad66;border-color:#875126}
.docmp-probes-toggle:hover,.docmp-probes-toggle:focus-visible{border-color:#ffad66;outline-offset:2px}
.docmp-probes-content[hidden]{display:none}
.docmp-probes p{margin:5px 0;font-size:12px;line-height:1.5;color:inherit}
.docmp-probes-list{max-height:580px;overflow:auto;margin-top:8px}
.docmp-probe{border-top:1px solid #56391f;padding:9px 3px}
.docmp-probe summary{cursor:pointer;font-weight:600;font-size:12px;line-height:1.6;color:#ffad66}
.docmp-probe-meta{font-size:12px;line-height:1.6;overflow-wrap:anywhere;margin:8px 0}
.docmp-probe-bodies{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px;margin:8px 0}
.docmp-probe-bodies h3{font-size:12px;margin:0 0 6px;color:inherit}
.docmp-probe-bodies pre{margin:0;padding:10px;border:1px solid #56391f;border-radius:6px;background:#0e0c0a;color:#ffad66;white-space:pre-wrap;overflow-wrap:anywhere;max-height:360px;overflow:auto;font-size:12px}
@media(max-width:800px){.docmp-probe-bodies{grid-template-columns:1fr}}
.servicebus-health{margin:0 0 16px;padding:14px;border:1px solid var(--border);border-radius:10px;background:var(--panel)}
.servicebus-health-heading{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-bottom:10px}
.servicebus-health-heading h2{font-size:14px;margin:0;color:#c7d9f2}
.servicebus-health-grid{display:grid;grid-template-columns:repeat(4,minmax(130px,1fr));gap:10px}
.servicebus-health-card{border:1px solid var(--border);border-radius:8px;padding:10px;background:#08111a}
.servicebus-health-label{font-size:11px;color:var(--muted);margin-bottom:6px}
.servicebus-health-value{font-size:18px;font-weight:700;font-variant-numeric:tabular-nums;color:var(--text)}
.servicebus-health-age{margin-top:12px;border-top:1px solid var(--border);padding-top:10px}
.servicebus-health-age summary{cursor:pointer;color:#c7d9f2;font-size:12px;font-weight:600}
.servicebus-health-note,.servicebus-health-error{margin-top:9px;font-size:11px;line-height:1.45;color:var(--muted)}
.servicebus-health-error{color:var(--amber)}
@media(max-width:800px){.servicebus-health-grid{grid-template-columns:repeat(2,minmax(120px,1fr))}.servicebus-health-heading{align-items:flex-start;flex-direction:column}}
.timing-summary{margin:0 0 16px;padding:14px;border:1px solid var(--border);border-radius:10px;background:var(--panel)}
.timing-range-controls{display:flex;align-items:center;gap:9px;flex-wrap:wrap;margin:0 0 12px;color:var(--muted);font-size:12px}
.timing-range-controls select,.timing-range-controls input,.timing-range-controls button{border:1px solid var(--border);border-radius:6px;background:#0a121c;color:var(--text);padding:7px 9px;font:inherit}
.custom-timing-range{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
.custom-timing-range[hidden]{display:none}
.timing-range-error{color:#ff7b91}

.timing-summary-heading{display:flex;justify-content:space-between;align-items:center;gap:12px;margin-bottom:10px}
.timing-summary-title{display:flex;align-items:center;gap:8px;min-width:0;position:relative}
.timing-summary-heading h2{font-size:14px;margin:0;color:#c7d9f2}
.timing-help{position:relative;flex:none}
.metric-label{display:flex;align-items:center;gap:6px}
.metric-info{position:relative;display:inline-flex;flex:none}
.metric-info summary{list-style:none;display:inline-flex;align-items:center;justify-content:center;width:15px;height:15px;border:1px solid #314154;border-radius:50%;color:#829bb7;font:700 10px/1 system-ui;cursor:pointer;text-transform:none;letter-spacing:0}
.metric-info summary::-webkit-details-marker{display:none}
.metric-info summary:hover,.metric-info summary:focus-visible,.metric-info[open] summary{border-color:var(--cyan);color:var(--cyan);outline:none}
.metric-info-popover{position:absolute;left:0;top:calc(100% + 6px);z-index:40;width:min(270px,calc(100vw - 80px));padding:9px 11px;border:1px solid #314154;border-radius:8px;background:#0b111a;box-shadow:0 12px 30px rgba(0,0,0,.45);color:var(--text);font-size:11px;font-weight:400;line-height:1.45;letter-spacing:normal;text-transform:none}
.timing-help summary{list-style:none;display:inline-flex;align-items:center;justify-content:center;width:22px;height:22px;border:1px solid #314154;border-radius:50%;color:#9db1c7;cursor:pointer}
.timing-help summary::-webkit-details-marker{display:none}
.timing-help summary:hover,.timing-help summary:focus-visible,.timing-help[open] summary{border-color:var(--cyan);color:var(--cyan);outline:none}
.timing-help summary svg{width:14px;height:14px;fill:none;stroke:currentColor;stroke-width:1.8;stroke-linecap:round;stroke-linejoin:round}
.timing-help-popover{position:absolute;left:0;top:calc(100% + 9px);z-index:30;width:min(480px,calc(100vw - 56px));max-height:min(72vh,560px);overflow:auto;padding:14px 16px;border:1px solid #314154;border-radius:10px;background:#0b111a;box-shadow:0 18px 44px rgba(0,0,0,.5);color:var(--text);font-size:12px;line-height:1.5}
.timing-help-popover h3{font-size:13px;margin:0 0 7px;color:#d9e7fa}
.timing-help-popover p{margin:7px 0}
.timing-help-popover dl{display:grid;grid-template-columns:110px 1fr;gap:7px 10px;margin:10px 0}
.timing-help-popover dt{font-weight:700;color:#c7d9f2}
.timing-help-popover dd{margin:0;color:#b4c3d5}
.timing-averages{display:grid;grid-template-columns:repeat(5,minmax(130px,1fr));gap:10px}
.timing-average-card{border:1px solid var(--border);border-radius:8px;padding:10px;background:#08111a}
.timing-average-card.green{border-color:#17613b}.timing-average-card.yellow{border-color:#806325}.timing-average-card.red{border-color:#743535}
.timing-average-label{font-size:11px;color:var(--muted);margin-bottom:6px}
.timing-average-value{font-size:18px;font-weight:700;font-variant-numeric:tabular-nums}
.timing-average-card.green .timing-average-value{color:var(--green)}
.timing-diagnostic-note{margin-top:10px;padding:9px 11px;border:1px solid #344456;border-radius:8px;color:#b4c3d5;font-size:12px;line-height:1.45}
.timing-average-card.yellow .timing-average-value{color:var(--amber)}
.timing-average-card.red .timing-average-value{color:var(--red)}
.timing-average-count,.timing-legend{font-size:10px;color:var(--muted);margin-top:5px}
.timing-legend{margin-top:10px}
.pill{padding:5px 9px;border:1px solid var(--border);border-radius:999px;background:#09111a;font-size:12px;color:var(--muted)}
.table-wrap{border:1px solid var(--border);border-radius:10px;overflow:auto;background:var(--panel);box-shadow:0 18px 60px rgba(0,0,0,.25)}
table{width:100%;border-collapse:collapse;min-width:1150px}
th,td{padding:10px 12px;border-bottom:1px solid var(--border);font-size:12px;vertical-align:top}
th{position:sticky;top:0;background:#0c1621;color:#9fb4cf;text-align:left;white-space:nowrap;cursor:pointer;user-select:none}
th:hover{color:#dceaff}
tr.data-row{cursor:pointer}
tr.data-row:hover{background:#0f1a27}
td.id{font-family:ui-monospace,SFMono-Regular,Consolas,monospace;max-width:300px;white-space:normal;overflow-wrap:anywhere}
.id-secondary{display:block;margin-top:3px;font-family:ui-sans-serif,system-ui,sans-serif;font-size:10px;color:var(--muted)}
.tag{display:inline-block;padding:2px 7px;border-radius:999px;font-size:11px;border:1px solid #29445f;white-space:nowrap}
.tag.APIM{color:var(--green)}.tag.ServiceBus{color:var(--amber)}
.status-Completed{color:var(--green)}.status-Buffered{color:var(--amber)}.status-Alerted,.status-WritebackFailed,.status-Rejected{color:var(--red)}
.expand-row{display:none;background:#07101a}.expand-row.open{display:table-row}
.expand-cell{padding:16px}
.detail-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:10px;margin-bottom:14px}
.timing-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px;margin:0 0 14px}
.exchange-outcomes{margin:0 0 14px}.exchange-title{font-size:12px;font-weight:700;margin:0 0 8px;color:#c7d9f2}.exchange-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:10px}.exchange-step{border:1px solid var(--border);border-radius:8px;background:#08111a;padding:10px}.exchange-step.success{border-color:#145a3d}.exchange-step.warning{border-color:#6d5728}.exchange-step.error{border-color:#6b3038}.exchange-step.neutral{border-color:var(--border)}.exchange-step-heading{display:flex;align-items:center;justify-content:space-between;gap:10px;margin-bottom:5px}.exchange-step-name{font-size:11px;color:var(--muted);text-transform:uppercase;letter-spacing:.08em}.exchange-step-state{font-size:11px;font-weight:700}.exchange-step.success .exchange-step-state{color:var(--green)}.exchange-step.warning .exchange-step-state{color:var(--amber)}.exchange-step.error .exchange-step-state{color:var(--red)}.exchange-step-body{font-size:12px;line-height:1.45;color:#c7d9f2;overflow-wrap:anywhere}.exchange-note{font-size:11px;color:var(--muted);margin:8px 0 0}
.lifecycle-run{margin:0 0 12px;padding:12px;border:1px solid var(--border);border-radius:9px;background:#07101a}
.lifecycle-run-heading{display:flex;justify-content:space-between;gap:12px;align-items:center;margin-bottom:10px;font-size:12px}
.lifecycle-track{display:flex;align-items:stretch;gap:7px}
.lifecycle-stage{flex:1 1 0;min-width:125px;padding:10px;border:1px solid var(--border);border-radius:8px;background:#08111a}
.lifecycle-stage-title{font-size:10px;color:var(--muted);letter-spacing:.07em;text-transform:uppercase;min-height:28px}
.lifecycle-stage-state{font-size:12px;font-weight:700;margin:4px 0}
.lifecycle-stage-detail{font-size:11px;line-height:1.4;color:#b4c3d5;overflow-wrap:anywhere}
.lifecycle-stage.done{border-color:#17613b}.lifecycle-stage.done .lifecycle-stage-state{color:var(--green)}
.lifecycle-stage.waiting{border-color:#806325}.lifecycle-stage.waiting .lifecycle-stage-state{color:var(--amber)}
.lifecycle-stage.failed{border-color:#743535}.lifecycle-stage.failed .lifecycle-stage-state{color:var(--red)}
.lifecycle-stage.unknown .lifecycle-stage-state{color:var(--muted)}
.lifecycle-arrow{align-self:center;color:var(--cyan);font-size:24px;line-height:1}
.transaction-intro{margin:0 0 12px;color:var(--muted);font-size:12px;line-height:1.5}
.transaction-intro strong{font-family:ui-monospace,SFMono-Regular,Consolas,monospace;color:var(--text)}
.run-details{margin:8px 0 12px;border:1px solid var(--border);border-radius:8px;background:#09111b}
.run-details summary{padding:10px 12px;color:var(--cyan);cursor:pointer;font-size:12px}
.run-details[open] summary{border-bottom:1px solid var(--border)}
.run-details .detail-grid,.run-details .timing-grid,.run-details .exchange-outcomes,.run-details .payload-grid,.run-details .payload-note{margin-left:12px;margin-right:12px}

.card{border:1px solid var(--border);padding:10px;background:#08111a;border-radius:7px}
.label{font-size:10px;color:var(--muted);text-transform:uppercase;letter-spacing:.12em;margin-bottom:4px}
.payload-grid{display:grid;grid-template-columns:1fr 1fr;gap:14px}
.payload-panel{min-width:0}
.payload-title{font-size:12px;font-weight:700;margin:0 0 10px;color:#c7d9f2}
.payload-code{position:relative;overflow:hidden;border:1px solid var(--border);border-radius:12px;background:#020407}
.payload-code.has-copy pre{padding-top:40px}
.copy-button{position:absolute;top:8px;right:12px;z-index:1;display:inline-flex;align-items:center;justify-content:center;width:28px;height:28px;padding:5px;border:1px solid transparent;border-radius:6px;background:transparent;color:#aab8c8;cursor:pointer;transition:right .15s ease,background .15s ease,color .15s ease,border-color .15s ease}
.payload-code.has-scroll .copy-button{right:40px}
.copy-button:hover,.copy-button:focus-visible{border-color:#314154;background:#17202b;color:#f2f5f8;outline:none}.copy-button.copied{color:var(--green)}.copy-button svg{width:18px;height:18px;fill:none;stroke:currentColor;stroke-width:1.75;stroke-linecap:round;stroke-linejoin:round;vector-effect:non-scaling-stroke}
pre{margin:0;white-space:pre-wrap;word-break:break-word;background:transparent;border:0;padding:12px;border-radius:11px;max-height:420px;overflow:auto;scrollbar-color:#738195 #0b111a;scrollbar-width:thin;font:12px/1.5 ui-monospace,SFMono-Regular,Consolas,monospace}
pre::-webkit-scrollbar{width:12px;height:12px}
pre::-webkit-scrollbar-track{background:#0b111a}
pre::-webkit-scrollbar-thumb{background:#738195;border:3px solid #0b111a;border-radius:9px}
pre::-webkit-scrollbar-button{display:none;width:0;height:0}
pre::-webkit-scrollbar-corner{background:#0b111a}
.json-key{color:var(--blue)}.json-string{color:var(--green)}.json-number{color:var(--amber)}.json-boolean{color:var(--purple)}.json-null{color:var(--red)}
.payload-note{color:var(--amber);font-size:12px;padding:10px;margin:0 0 12px;border:1px dashed #6d5728;border-radius:7px}
.empty{padding:28px;text-align:center;color:var(--muted)}
@media(max-width:1100px){.timing-averages{grid-template-columns:repeat(3,minmax(130px,1fr))}}
@media(max-width:900px){.toolbar{grid-template-columns:1fr 1fr}.payload-grid{grid-template-columns:1fr}.timing-averages{grid-template-columns:repeat(2,minmax(130px,1fr))}.lifecycle-track{overflow-x:auto;padding-bottom:6px}.lifecycle-stage{min-width:150px}.lifecycle-arrow{flex:0 0 auto}}
@media(max-width:480px){.timing-averages{grid-template-columns:1fr}}
</style>
</head>
<body>
<header>
  <div><h1>PROJECT PULSE REQUESTS</h1><div class="sub">Recent APIM and Service Bus activity</div></div>
  <div class="header-actions">
    <span class="build-version" title="Build version, configured environment, and runtime role">BUILD v{{BUILD_VERSION}} · {{ENVIRONMENT}} · {{ROLE}}</span>
    <span class="signed-in-user">Signed in as <strong>{{SIGNED_IN_USER}}</strong></span>
    <a class="sign-out" href="/.auth/logout?post_logout_redirect_uri=%2F">Sign out</a>
    <a href="/ledger.html">Lifecycle ledger</a>
    <a href="/batches.html">Batch reconciliation</a>
    <a href="/">Home</a>
  </div>
</header>
<main>
  <div class="toolbar">
    <input id="search" type="search" placeholder="Search all history: correlation ID, RTA request ID, batch, status..." oninput="queueSearch()">
    <select id="destination" onchange="render()">
      <option value="">All destinations</option>
      <option value="APIM">APIM</option>
      <option value="ServiceBus">Service Bus</option>
    </select>
    <select id="historyRange" aria-label="Filter request history by time" onchange="changeHistoryRange()">
      <option value="5m">Last 5 minutes</option>
      <option value="1h">Last hour</option>
      <option value="24h" selected>Last 24 hours</option>
      <option value="7d">Last week</option>
      <option value="all">All time</option>
    </select>
    <button onclick="load()">Refresh</button>
    {{POLL_CONTROL}}
    <label class="refresh-control">Runs
      <select id="runOrder" aria-label="Run order" onchange="changeRunOrder()">
        <option value="asc">Oldest first (1 → latest)</option>
        <option value="desc">Newest first (latest → 1)</option>
      </select>
    </label>
    <label class="refresh-control">Page size
      <select id="historyPageSize" aria-label="History records per page" onchange="changePageSize()">
        <option value="100" selected>100</option>
        <option value="200">200</option>
        <option value="300">300</option>
      </select>
    </label>
    <label class="refresh-control">Auto refresh
      <select id="refreshInterval" aria-label="Auto refresh interval" onchange="setRefreshRate()">
        <option value="5">5 seconds</option>
        <option value="10">10 seconds</option>
        <option value="30" selected>30 seconds</option>
        <option value="60">60 seconds</option>
        <option value="300">5 minutes</option>
      </select>
    </label>
    <span id="status" class="muted"></span>
  </div>
  <div class="history-cleanup" role="group" aria-label="Delete request history">
    <label for="cleanupRange">Delete history</label>
    <select id="cleanupRange" aria-label="History to delete">
      <option value="24h">Last 24 hours</option>
      <option value="7d">Last week</option>
      <option value="30d">Last 30 days</option>
      <option value="all">All history</option>
    </select>
    <button id="cleanupButton" type="button" onclick="deleteHistory()">Delete…</button>
    <span id="cleanupStatus" class="history-cleanup-status" role="status" aria-live="polite"></span>
    <div id="cleanupProgress" class="history-cleanup-progress" hidden>
      <progress id="cleanupProgressBar" max="100" value="0" aria-label="History deletion progress"></progress>
      <span id="cleanupProgressLabel" class="history-cleanup-status"></span>
    </div>
  </div>
  <section class="history-auto-cleanup" aria-label="Automatic request-history cleanup">
    <div class="history-auto-cleanup-title">Automatic history cleanup</div>
    <label class="auto-cleanup-toggle" for="autoCleanupEnabled">
      <input id="autoCleanupEnabled" type="checkbox">
      Automatically delete old history
    </label>
    <label for="autoCleanupRetention">Delete records older than</label>
    <input id="autoCleanupRetention" type="number" min="1" max="525600" value="10" aria-label="History retention age in minutes">
    <span class="muted">minutes</span>
    <label for="autoCleanupInterval">Check every</label>
    <input id="autoCleanupInterval" type="number" min="1" max="1440" value="10" aria-label="Automatic cleanup check interval in minutes">
    <span class="muted">minutes</span>
    <button id="autoCleanupSave" type="button" onclick="saveAutoCleanupSettings()">Save</button>
    <span id="autoCleanupStatus" class="history-auto-cleanup-status" role="status" aria-live="polite">Loading saved settings…</span>
    <div class="history-auto-cleanup-note">When enabled, Project Pulse permanently deletes request history and matching poll details after they pass the retention age. Unreferenced payload files are deleted too. Settings apply across both app roles; automatic cleanup runs from the RTA role.</div>
  </section>
  <div id="summary" class="summary"></div>
  <section class="docmp-probes" aria-labelledby="docmpProbesTitle">
    <div class="docmp-probes-header">
      <h2 id="docmpProbesTitle">DOCMP health probes | Synthetic recovery validation</h2>
      <button id="docmpProbeToggle" class="docmp-probes-toggle" type="button" aria-controls="docmpProbeContent" aria-expanded="true" onclick="toggleDocmpProbeHistory()">Hide DOCMP probes</button>
    </div>
    <div id="docmpProbeContent" class="docmp-probes-content">
      <p>Isolated connectivity checks only. Not real RTA requests; never written back to RTA or included in claim totals. Select a probe to inspect its sent and returned bodies.</p>
      <p id="docmpProbeStatus" role="status" aria-live="polite">Loading recent DOCMP health probes...</p>
      <div id="docmpProbeList" class="docmp-probes-list"></div>
    </div>
  </section>
  <section class="servicebus-health" aria-labelledby="serviceBusHealthTitle">
    <div class="servicebus-health-heading">
      <h2 id="serviceBusHealthTitle">Service Bus queue health</h2>
      <span id="serviceBusHealthUpdated" class="muted" role="status" aria-live="polite">Loading queue metrics…</span>
    </div>
    <div id="serviceBusHealthError" class="servicebus-health-error" role="status" hidden></div>
    <div id="serviceBusHealthMetrics" class="servicebus-health-grid" aria-live="polite">
      <div class="servicebus-health-card"><div class="servicebus-health-label">Pending messages</div><div id="serviceBusPending" class="servicebus-health-value">—</div></div>
      <div class="servicebus-health-card"><div class="servicebus-health-label">Active now</div><div id="serviceBusActive" class="servicebus-health-value">—</div></div>
      <div class="servicebus-health-card"><div class="servicebus-health-label">Scheduled retries</div><div id="serviceBusScheduled" class="servicebus-health-value">—</div></div>
      <div class="servicebus-health-card"><div class="servicebus-health-label">Dead-lettered</div><div id="serviceBusDeadLetter" class="servicebus-health-value">—</div></div>
    </div>
    <details class="servicebus-health-age">
      <summary>Message age sample</summary>
      <div class="servicebus-health-grid" style="margin-top:10px">
        <div class="servicebus-health-card"><div class="servicebus-health-label">Average age</div><div id="serviceBusAverageAge" class="servicebus-health-value">—</div></div>
        <div class="servicebus-health-card"><div class="servicebus-health-label">Oldest age</div><div id="serviceBusOldestAge" class="servicebus-health-value">—</div></div>
        <div class="servicebus-health-card"><div class="servicebus-health-label">Newest age</div><div id="serviceBusYoungestAge" class="servicebus-health-value">—</div></div>
        <div class="servicebus-health-card"><div class="servicebus-health-label">Messages sampled</div><div id="serviceBusAgeSampleCount" class="servicebus-health-value">—</div></div>
      </div>
      <div id="serviceBusAgeNote" class="servicebus-health-note">Age is sampled from up to 100 active messages. Scheduled retries are counted separately.</div>
    </details>
  </section>
  <section class="timing-summary" aria-label="Average request timings">
    <div class="timing-summary-heading">
      <div class="timing-summary-title">
        <h2 id="timingTitle">Average time per record run — All time</h2>
        <details class="timing-help">
          <summary aria-label="Explain the average timing metrics" title="What do these averages mean?">
            <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"></circle><path d="M12 11v5"></path><circle cx="12" cy="8" r=".7" fill="currentColor" stroke="none"></circle></svg>
          </summary>
          <div class="timing-help-popover" role="region" aria-label="Average timing explanations">
            <h3>How to read these averages</h3>
            <p>Each card shows the average time for one record run, and its count is how many runs had a saved time for that step. Retries can count again. Records run concurrently, so these per-record times overlap and must not be added together to estimate total elapsed time. The observed-throughput summary below uses poll timestamps and record counts to show wall-clock performance.</p>
            <dl>
              <dt>RTA pull</dt><dd>Time for Project Pulse to fetch pending requests from RTA and read/parse the response. RTA processing, network or TLS latency, and larger pages can add time.</dd>
              <dt>Translation</dt><dd>Time to map the RTA item into the outbound DOCMP JSON. App CPU pressure or larger, more complex payloads can increase it.</dd>
              <dt>APIM round trip</dt><dd>Time to send the request through APIM and read the response body. It includes APIM, DOCMP/backend, and network time, so this metric does not separate those parts.</dd>
              <dt>RTA writeback</dt><dd>Time to translate the response and send the status/result PUT to RTA. RTA processing, network latency, and retries can add time.</dd>
              <dt>End-to-end</dt><dd>Elapsed time from when the RTA poll response has been read and parsed and its records are available to when this record's outcome is recorded. It excludes the RTA pull card and includes other processing overhead, so it can be longer than the translation, APIM, and writeback cards combined.</dd>
            </dl>
            <p>When RTA writeback is enabled, its timer includes the PUT calls, retries, and configured retry delays. The count below shows record runs with a saved RTA status PUT failure; it does not mean every run was retried.</p>
            <p>Use the record's correlation ID to find the writeback warning/error logs, which record the observed HTTP status or exception category and attempt count. Averages alone cannot identify the cause, and APIM round-trip time still combines APIM, DOCMP/backend, and network time.</p>
          </div>
        </details>
      </div>
      <span id="timingUpdated" class="muted">Calculating…</span>
    </div>
    <div class="timing-range-controls">
      <label for="timingRange">Time range</label>
      <select id="timingRange" onchange="onTimingRangeChange()">
        <option value="7d">Last 7 days</option>
        <option value="30d">Last 30 days</option>
        <option value="365d">Last year</option>
        <option value="all" selected>All time</option>
        <option value="custom">Custom</option>
      </select>
      <div id="customTimingRange" class="custom-timing-range" hidden>
        <label for="timingFrom">From</label><input id="timingFrom" type="datetime-local" />
        <label for="timingTo">To</label><input id="timingTo" type="datetime-local" />
        <button type="button" onclick="applyCustomTimingRange()">Apply</button>
      </div>
      <span id="timingRangeError" class="timing-range-error" role="status"></span>
    </div>
    <div id="timingAverages" class="timing-averages"><span class="muted">Calculating averages…</span></div>
    <div id="timingThroughput" class="timing-diagnostic-note">Calculating observed wall-clock throughput…</div>
    <div id="timingDiagnostics" class="timing-diagnostic-note">Loading diagnostic summary…</div>
    <div class="timing-legend">Starting thresholds: RTA/APIM/writeback green ≤1s, yellow ≤5s, red &gt;5s; translation green ≤100ms, yellow ≤500ms, red &gt;500ms; total green ≤5s, yellow ≤15s, red &gt;15s.</div>
  </section>
  <div class="table-wrap">
    <table>
      <thead><tr>
        <th data-key="UpdatedAtUtc">Updated ↕</th>
        <th data-key="AttemptCount">Runs ↕</th>
        <th data-key="UniqueId">Transaction / Unique ID ↕</th>
        <th data-key="Status">Latest status ↕</th>
        <th data-key="Destination">Destination ↕</th>
        <th data-key="ProcessingRole">Processed by ↕</th>
        <th data-key="HttpStatusCode">HTTP ↕</th>
        <th data-key="BusinessResponseCode">Business Code ↕</th>
        <th data-key="Reason">Reason ↕</th>
      </tr></thead>
      <tbody id="rows"></tbody>
    </table>
  </div>
  <div class="load-more-wrap"><button id="loadMoreButton" onclick="loadMore()" hidden>Load more</button></div>
</main>
<script>
let serviceBusHealthLoading=false; let serviceBusHealthLastFetch=0;
let items=[]; let sortKey='UpdatedAtUtc'; let sortDir='desc'; let expandedRecordId=null; let visibleGroups=new Map(); let refreshTimer=null; let openRunDetails=new Map(); let renderGeneration=0; let activeViewState=null; let searchTimer=null; let activeSearch=''; let nextPageToken=null; let historyTotalCount=null; let rangeStartUtc=null; let loading=false; let averagesLoading=false; let averagesRequestId=0; const detailCache=new Map();

function durationLabel(value){
  if(value===null||value===undefined)return 'N/A';
  const ms=Math.max(0,Number(value));
  return ms>=1000?(ms/1000).toFixed(2)+' s':Math.round(ms)+' ms';
}
function groupByBatch(source){
  const groups=new Map();
  for(const item of source){
    const key=item.BatchId||item.RecordId;
    if(!groups.has(key))groups.set(key,[]);
    groups.get(key).push(item);
  }
  return Array.from(groups.values()).map(group=>{
    const representative=group.slice().sort((a,b)=>Date.parse(b.UpdatedAtUtc||0)-Date.parse(a.UpdatedAtUtc||0))[0];
    const uniqueIds=[...new Set(group.map(x=>x.UniqueId).filter(Boolean))];
    const requestIds=[...new Set(group.map(x=>x.RtaRequestId).filter(Boolean))];
    return {...representative,ClaimCount:group.length,UniqueId:uniqueIds.length===1?uniqueIds[0]:uniqueIds.join(', '),RtaRequestIds:requestIds,RecordId:representative.RecordId};
  });
}
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
function processorLabel(role){
  if(role==='RTA')return 'RTA Poller';
  if(role==='SERVICEBUS')return 'Service Bus Worker';
  return 'Unknown (legacy record)';
}
function syntaxHighlight(value){
  if(value===null||value===undefined||value==='') return '<span class="muted">No payload recorded</span>';
  let text=String(value);
  try{text=JSON.stringify(JSON.parse(text),null,2)}catch{}
  return esc(text).replace(/(&quot;.*?&quot;)(\s*:)?|\b(true|false)\b|\b(null)\b|-?\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b/g,(m,str,colon,bool,nul)=>{
    if(str) return '<span class="'+(colon?'json-key':'json-string')+'">'+str+'</span>'+(colon||'');
    if(bool) return '<span class="json-boolean">'+bool+'</span>';
    if(nul) return '<span class="json-null">'+nul+'</span>';
    return '<span class="json-number">'+m+'</span>';
  });
}
function syncCopyButtonOffsets(root=document){
  root.querySelectorAll('.payload-code.has-copy').forEach(code=>{
    const pre=code.querySelector('pre');
    code.classList.toggle('has-scroll',!!pre&&pre.scrollHeight>pre.clientHeight+1);
  });
}
function payloadPanel(title,payload){
  const hasPayload=payload!==null&&payload!==undefined&&payload!=='';
  const copyButton=hasPayload
    ? '<button type="button" class="copy-button" aria-label="Copy JSON" title="Copy JSON" onclick="event.stopPropagation();copyPayload(this)"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="8" y="8" width="12" height="12" rx="2"></rect><path d="M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2"></path></svg></button>'
    : '';
  return '<div class="payload-panel"><div class="payload-title">'+esc(title)+'</div><div class="payload-code'+(hasPayload?' has-copy':'')+'">'+copyButton+'<pre>'+syntaxHighlight(payload)+'</pre></div></div>';
}
async function copyPayload(button){
  const pre=button.closest('.payload-panel')?.querySelector('pre');
  const text=pre?.textContent||'';
  if(!text.trim()||text.trim()==='No payload recorded')return;
  try{
    if(navigator.clipboard&&window.isSecureContext){
      await navigator.clipboard.writeText(text);
    }else{
      const temporary=document.createElement('textarea');
      temporary.value=text;
      temporary.style.position='fixed';
      temporary.style.opacity='0';
      document.body.appendChild(temporary);
      temporary.select();
      const copied=document.execCommand('copy');
      temporary.remove();
      if(!copied)throw new Error('Clipboard copy failed');
    }
    button.classList.add('copied');
    button.title='Copied';
    button.setAttribute('aria-label','Copied');
    setTimeout(()=>{button.classList.remove('copied');button.title='Copy JSON';button.setAttribute('aria-label','Copy JSON')},1200);
  }catch{
    button.title='Copy failed';
    button.setAttribute('aria-label','Copy failed');
  }
}
function compare(a,b){
  let av=a?.[sortKey], bv=b?.[sortKey];
  if(sortKey==='UpdatedAtUtc'){av=Date.parse(av||0);bv=Date.parse(bv||0)}
  else if(sortKey==='HttpStatusCode'||sortKey==='ClaimCount'||sortKey==='AttemptCount'){av=Number(av??-1);bv=Number(bv??-1)}
  else{av=String(av??'').toLowerCase();bv=String(bv??'').toLowerCase()}
  if(av<bv)return sortDir==='asc'?-1:1;if(av>bv)return sortDir==='asc'?1:-1;return 0;
}
function groupByUniqueId(source){
  const groups=new Map();
  for(const item of source){
    const displayId=String(item.UniqueId||'').trim();
    const key=(displayId||String(item.RecordId||'unknown')).toLowerCase();
    if(!groups.has(key))groups.set(key,[]);
    groups.get(key).push(item);
  }
  return Array.from(groups.entries()).map(([key,records])=>{
    const attempts=records.slice().sort((a,b)=>Date.parse(a.UpdatedAtUtc||a.CreatedAtUtc||0)-Date.parse(b.UpdatedAtUtc||b.CreatedAtUtc||0));
    const latest=attempts[attempts.length-1];
    return {
      ...latest,
      GroupKey:key,
      AttemptItems:attempts,
      AttemptCount:attempts.length,
      RtaRequestIds:[...new Set(attempts.map(x=>x.RtaRequestId).filter(Boolean))]
    };
  });
}
function filtered(){
  const q=document.getElementById('search').value.trim().toLowerCase();
  const dest=document.getElementById('destination').value;
  return groupByUniqueId(items).filter(x=>{
    const records=x.AttemptItems||[x];
    const matchesDestination=!dest||records.some(record=>record.Destination===dest);
    const matchesSearch=!q||records.some(record=>[
      record.UniqueId,record.RtaRequestId,record.Status,record.Destination,record.ProcessingRole,
      record.HttpStatusCode,record.BusinessResponseCode,record.Reason,record.BatchId
    ].some(value=>String(value??'').toLowerCase().includes(q)));
    return matchesDestination&&matchesSearch;
  }).sort(compare);
}
function renderSummary(list){
  const apim=list.filter(x=>x.Destination==='APIM').length, sb=list.filter(x=>x.Destination==='ServiceBus').length;
  const completed=list.filter(x=>x.Status==='Completed').length, buffered=list.filter(x=>x.Status==='Buffered').length;
  const alerted=list.filter(x=>x.Status==='Alerted').length;
  document.getElementById('summary').innerHTML=
    '<span class="pill">'+list.length.toLocaleString()+' transaction(s) visible</span>'+
    '<span class="pill">'+items.length.toLocaleString()+' history record(s) loaded</span>'+
    '<span class="pill">'+apim.toLocaleString()+' APIM</span>'+
    '<span class="pill">'+sb.toLocaleString()+' Service Bus</span>'+
    '<span class="pill">'+completed.toLocaleString()+' completed</span>'+
    '<span class="pill">'+buffered.toLocaleString()+' buffered</span>'+
    '<span class="pill">'+alerted.toLocaleString()+' alerted</span>';
}
function captureViewState(){
  const body=document.getElementById('rows');
  const expanded=body.querySelector('.expand-row.open');
  const anchor=Array.from(body.querySelectorAll('.data-row')).find(row=>{
    const rect=row.getBoundingClientRect();
    return rect.bottom>0&&rect.top<window.innerHeight;
  });
  const openRuns=new Map();
  body.querySelectorAll('.expand-row.open').forEach(row=>{
    const key=row.dataset.groupKey;
    const indices=new Set(Array.from(row.querySelectorAll('.run-details')).flatMap(detail=>detail.open?[Number(detail.dataset.runIndex)]:[]));
    openRuns.set(key,indices);
  });
  openRuns.forEach((indices,key)=>{
    if(indices.size)openRunDetails.set(key,indices);
    else openRunDetails.delete(key);
  });
  return {
    scrollY:window.scrollY,
    anchorGroupKey:anchor?.dataset.groupKey||expanded?.dataset.groupKey||null,
    anchorTop:anchor?.getBoundingClientRect().top??expanded?.getBoundingClientRect().top??null
  };
}
function restoreViewState(view){
  if(!view)return;
  requestAnimationFrame(()=>{
    if(view.anchorGroupKey&&view.anchorTop!==null){
      const row=Array.from(document.querySelectorAll('#rows .data-row')).find(x=>x.dataset.groupKey===view.anchorGroupKey);
      if(row){window.scrollBy(0,row.getBoundingClientRect().top-view.anchorTop);return}
    }
    window.scrollTo(0,view.scrollY);
  });
}
function render(){
  const view=captureViewState();
  activeViewState=view;
  const renderId=++renderGeneration;
  const list=filtered(); renderSummary(list);
  visibleGroups=new Map(list.map(group=>[group.GroupKey,group]));
  const tbody=document.getElementById('rows');
  if(!list.length){expandedRecordId=null;tbody.innerHTML='<tr><td colspan="9" class="empty">No matching transactions</td></tr>';return}
  tbody.innerHTML=list.map((x,i)=>{
    const key='row-'+i;
    const attemptLabel=x.AttemptCount===1?'1 run':x.AttemptCount.toLocaleString()+' runs';
    return '<tr class="data-row" data-expand-id="'+key+'" data-group-key="'+esc(x.GroupKey)+'">'+
      '<td>'+new Date(x.UpdatedAtUtc).toLocaleString()+'</td>'+
      '<td>'+esc(attemptLabel)+'</td>'+
      '<td class="id" title="'+esc('Unique ID: '+x.UniqueId+'; RTA request IDs: '+(x.RtaRequestIds||[]).join(', '))+'">'+esc(x.UniqueId)+((x.RtaRequestIds||[]).length?'<span class="id-secondary">RTA request ID: '+esc(x.RtaRequestIds.join(', '))+'</span>':'')+'</td>'+
      '<td class="status-'+esc(x.Status)+'">'+esc(x.Status)+'</td>'+
      '<td><span class="tag '+esc(x.Destination)+'">'+esc(x.Destination)+'</span></td>'+
      '<td><span class="tag '+esc(x.ProcessingRole||'Unknown')+'">'+esc(processorLabel(x.ProcessingRole))+'</span></td>'+
      '<td>'+esc(x.HttpStatusCode??'')+'</td>'+
      '<td>'+esc(x.BusinessResponseCode??'')+'</td>'+
      '<td>'+esc(x.Reason??'')+'</td></tr>'+
      '<tr id="'+key+'" class="expand-row" data-group-key="'+esc(x.GroupKey)+'"><td colspan="9" class="expand-cell"><div class="muted">Loading lifecycle...</div></td></tr>';
  }).join('');
  tbody.querySelectorAll('.data-row').forEach(row=>row.addEventListener('click',()=>toggleDetail(row.dataset.expandId,row.dataset.groupKey)));
  if(expandedRecordId){
    const expandedRow=Array.from(tbody.querySelectorAll('.expand-row')).find(row=>row.dataset.groupKey===expandedRecordId);
    if(expandedRow){
      expandedRow.classList.add('open');
      void renderDetail(expandedRow,expandedRecordId,renderId,true);
    }else{
      expandedRecordId=null;
    }
  }
}
function writebackReasonText(reason){
  const messages={
    EmptyApimResponse:'APIM returned an empty response body.',
    InvalidApimResponseShape:'APIM response was not the expected JSON array.',
    ApimResponseCountMismatch:'APIM returned a different number of results than the submitted claim count.',
    MissingCorrelationId:'At least one APIM response item did not contain a correlation ID.',
    UnexpectedCorrelationId:'APIM returned a correlation ID that was not part of the submitted batch.',
    DuplicateCorrelationId:'APIM returned the same correlation ID more than once in the batch.',
    CorrelationIdSetMismatch:'The returned correlation-ID set did not exactly match the submitted batch.',
    RtaStatusWritebackFailed:'The RTA status PUT failed after APIM response validation succeeded. Project Pulse logs record each attempt and its observed HTTP status or exception, keyed by correlation ID.',
    ResultWritebackFailed:'RTA result writeback failed. This older record did not capture a more specific cause.'
  };
  return messages[reason]||('Writeback failed: '+(reason||'Unknown reason'));
}
function exchangeStep(name,state,body,tone){
  return '<div class="exchange-step '+tone+'"><div class="exchange-step-heading"><span class="exchange-step-name">'+esc(name)+'</span><span class="exchange-step-state">'+esc(state)+'</span></div><div class="exchange-step-body">'+body+'</div></div>';
}
function renderExchangeOutcomes(x){
  const source=x.InputSource==='MOCK'?'Mock API':x.InputSource==='RTA'?'RTA':'Request source';
  const pullTime=x.RtaPullDurationMs==null?'':' · '+x.RtaPullDurationMs+' ms';
  const pull=exchangeStep(source+' GET','Received','Request record reached Project Pulse polling. Per-poll HTTP status is not stored in request history.'+esc(pullTime),'success');

  const apimSent=!!x.SentToApimAtUtc;
  const tokenRejected=x.Status==='Rejected'&&x.Reason==='InvalidApimResponseToken';
  let apimState='Not sent',apimTone='neutral',apimBody='No APIM request is recorded.';
  if(apimSent){
    const code=x.HttpStatusCode;
    const hasResponse=!!x.ApimResponseAtUtc||code!=null;
    if(tokenRejected){apimState='Rejected';apimTone='error'}
    else if(code!=null&&code>=200&&code<300){apimState='Success';apimTone='success'}
    else if(code!=null){apimState='HTTP failure';apimTone='error'}
    else if(x.Status==='Buffered'&&x.Reason){apimState='No response';apimTone='error'}
    else if(hasResponse){apimState='Response received';apimTone='warning'}
    else {apimState='Waiting / no response';apimTone='warning'}
    apimBody='POST'+(code==null?'':' · HTTP '+esc(code))+
      (x.BusinessResponseCode?' · business code '+esc(x.BusinessResponseCode):'')+
      (tokenRejected?' · response-token validation failed.':x.Reason&&x.Status!=='Completed'&&x.Status!=='WritebackFailed'?' · '+esc(x.Reason):'');
  }
  const apim=exchangeStep('APIM / DOCMP POST',apimState,apimBody,apimTone);

  let writeState='No outcome recorded',writeTone='neutral',writeBody='RTA writeback details were not captured for this record.';
  if(x.RtaWritebackEnabled===false){
    writeState='Disabled';writeTone='neutral';writeBody='RTA status PUT was disabled by configuration.';
  }else if(x.RtaWritebackSucceeded===true){
    writeState='Success';writeTone='success';
    writeBody='PUT succeeded'+(x.RtaWritebackHttpStatusCode==null?'':' · HTTP '+esc(x.RtaWritebackHttpStatusCode))+
      (x.RtaWritebackAttempts==null?'':' · '+esc(x.RtaWritebackAttempts)+' attempt(s)')+'.';
  }else if(x.RtaWritebackSucceeded===false){
    writeState='Failed';writeTone='error';
    writeBody='PUT failed'+(x.RtaWritebackHttpStatusCode==null?'':' · HTTP '+esc(x.RtaWritebackHttpStatusCode))+
      (x.RtaWritebackAttempts==null?'':' · '+esc(x.RtaWritebackAttempts)+' attempt(s)')+
      (x.RtaWritebackFailureKind?' · '+esc(x.RtaWritebackFailureKind):'')+
      (x.RtaWritebackFailureMessage?'<br>'+esc(x.RtaWritebackFailureMessage):'');
  }else if(x.Status==='WritebackFailed'&&x.Reason==='RtaStatusWritebackFailed'){
    writeState='Failed';writeTone='error';
    writeBody='The RTA status PUT failed, but attempt-level details were not stored for this record. See the log stream for the observed HTTP status and attempt details.';
  }else if(!apimSent||tokenRejected||(x.HttpStatusCode!=null&&(x.HttpStatusCode<200||x.HttpStatusCode>=300))||(x.Status==='WritebackFailed'&&x.Reason!=='RtaStatusWritebackFailed')){
    writeState='Not attempted';writeTone='neutral';writeBody='The transaction did not proceed to an RTA status PUT.';
  }else if(x.RtaWritebackEnabled===true){
    writeState='Pending / not recorded';writeTone='warning';writeBody='No RTA PUT outcome is stored yet. Older records do not include attempt-level details.';
  }
  const writeback=exchangeStep('RTA status PUT',writeState,writeBody,writeTone);
  return '<section class="exchange-outcomes"><h3 class="exchange-title">Exchange outcomes</h3><div class="exchange-grid">'+pull+apim+writeback+'</div><div class="exchange-note">HTTP codes and retry details are shown when Project Pulse stored them. Exception text is the final failure message; full stack traces remain in the log stream.</div></section>';
}
function lifecycleStage(name,state,detail,tone){
  return '<article class="lifecycle-stage '+tone+'"><div class="lifecycle-stage-title">'+esc(name)+'</div>'+
    '<div class="lifecycle-stage-state">'+esc(state)+'</div><div class="lifecycle-stage-detail">'+detail+'</div></article>';
}
function apimAuthEvidence(x){
  const sent=x.ApimBearerTokenAttached===true?'🔑 Bearer token attached to request':x.ApimBearerTokenAttached===false?'No bearer token attached to request':'';
  if(x.ApimAuthConfirmed===true)return {sent,response:'🔑 APIM confirmed Entra token validation',tone:'done'};
  if(x.ApimAuthConfirmed===false)return {sent,response:'APIM auth-confirmation header not received',tone:'waiting'};
  if(x.ApimBearerTokenAttached===true)return {sent,response:'🔑 Waiting for APIM auth confirmation',tone:'waiting'};
  if(x.ApimBearerTokenAttached===false)return {sent,response:'APIM auth confirmation not recorded',tone:'waiting'};
  return {sent,response:'',tone:'unknown'};
}
function lifecycleRun(x,index){
  const source=x.InputSource==='MOCK'?'Mock API':x.InputSource==='RTA'?'RTA':'unknown source';
  const receivedDetail=x.RtaPullDurationMs==null
    ?'Pull duration not recorded'
    :(source==='Mock API'?'Mock API pull took ':'RTA pull took ')+durationLabel(x.RtaPullDurationMs);
  const received=lifecycleStage('Received from '+source,'GET completed',esc(receivedDetail),'done');

  const sent=x.SentToApimAtUtc;
  const responseAt=x.ApimResponseAtUtc;
  const sentDetails=[];
  const authEvidence=apimAuthEvidence(x);
  let sentState='Not recorded',sentTone='unknown';
  if(responseAt){
    sentState='POST sent';sentTone='done';
    sentDetails.push(sent?'Started '+esc(new Date(sent).toLocaleString()):'Start time not recorded');
  }else if(sent){
    sentState='Attempt logged';sentTone='waiting';
    sentDetails.push('Logged '+esc(new Date(sent).toLocaleString()));
    sentDetails.push('No APIM response recorded');
  }else{
    sentDetails.push('No APIM POST attempt is stored.');
  }
  if(authEvidence.sent)sentDetails.push(esc(authEvidence.sent));
  const sentStep=lifecycleStage('Sent to APIM / DOCMP',sentState,sentDetails.join(' · '),sentTone);

  const http=x.HttpStatusCode;
  let responseState='No response recorded',responseTone='unknown';
  let responseDetails=[];
  if(responseAt||http!=null){
    const businessFailure=x.Status==='Alerted'&&!!x.BusinessResponseCode;
    responseState=http==null?'Response received':'HTTP '+http+(businessFailure?' · business error':'');
    responseTone=http!=null&&(http<200||http>=300)?'failed':(businessFailure?'failed':'done');
    if(responseAt)responseDetails.push('Returned '+esc(new Date(responseAt).toLocaleString()));
    if(x.ApimRoundTripDurationMs!=null)responseDetails.push('APIM round trip '+durationLabel(x.ApimRoundTripDurationMs));
    if(x.BusinessResponseCode&&x.BusinessResponseCode!=='BatchCompleted')responseDetails.push('Business code '+esc(x.BusinessResponseCode));
    if(x.Reason&&x.Reason!=='BatchCompleted')responseDetails.push(esc(x.Reason));
    if(authEvidence.response)responseDetails.push(esc(authEvidence.response));
    if(x.ApimAuthConfirmed===false&&http!=null&&http>=200&&http<300)responseTone='waiting';
    if(!responseDetails.length)responseDetails.push('Response recorded');
  }else if(sent){
    responseState='Waiting / no response';responseTone='waiting';
    responseDetails.push('No APIM response is stored for this run.');
    if(authEvidence.response)responseDetails.push(esc(authEvidence.response));
  }else{
    responseDetails.push('No response timestamp or HTTP status is stored.');
  }
  const responseStep=lifecycleStage('Returned from APIM',responseState,responseDetails.join(' · '),responseTone);

  let busState='No event recorded',busTone='unknown',busDetail='No Service Bus milestone is stored for this run.';
  if(x.BufferedToServiceBusAtUtc){
    busState='Queued';busTone='done';busDetail=esc(new Date(x.BufferedToServiceBusAtUtc).toLocaleString())+(x.Reason?' · '+esc(x.Reason):'');
  }else if(x.Status==='BufferFailed'||x.Reason==='ServiceBusBufferFailed'){
    busState='Queue attempt failed';busTone='failed';busDetail=x.Reason?esc(x.Reason):'Service Bus enqueue failed.';
  }else if(x.Status==='Buffered'){
    busState='Buffered · time not recorded';busTone='waiting';busDetail='The record is marked Buffered, but no queue timestamp is stored.';
  }else if(x.ProcessingRole==='SERVICEBUS'){
    busState='Worker processed';busTone='done';busDetail='This run was handled by the Service Bus worker · outcome updated '+esc(new Date(x.UpdatedAtUtc).toLocaleString());
  }
  const busStep=lifecycleStage('Service Bus',busState,busDetail,busTone);

  let putState='Outcome not recorded',putTone='unknown',putDetail='No RTA status PUT outcome is stored for this run.';
  if(x.RtaWritebackEnabled===false){
    putState='Disabled';putDetail='RTA writeback was disabled by configuration.';
  }else if(x.RtaWritebackAttempted===false){
    putState='Not attempted';putDetail='This run did not attempt an RTA status PUT.';
  }else if(x.RtaWritebackAttempted===true&&x.RtaWritebackSucceeded==null){
    putState='Attempted · outcome unknown';putTone='waiting';
    putDetail='A PUT attempt is recorded, but its success/failure result was not stored.';
  }else if(x.RtaWritebackSucceeded!=null){
    const succeeded=x.RtaWritebackSucceeded===true;
    putState=succeeded?'Succeeded':'Failed';putTone=succeeded?'done':'failed';
    const putDetails=[];
    if(x.RtaWritebackHttpStatusCode!=null)putDetails.push('HTTP '+x.RtaWritebackHttpStatusCode);
    if(x.RtaWritebackAttempts!=null)putDetails.push(x.RtaWritebackAttempts+' attempt(s)');
    if(x.RtaWritebackDurationMs!=null)putDetails.push('Writeback took '+durationLabel(x.RtaWritebackDurationMs));
    putDetails.push(x.RtaWritebackCompletedAtUtc
      ?'Completed '+esc(new Date(x.RtaWritebackCompletedAtUtc).toLocaleString())
      :'Completion time not recorded');
    if(x.RtaWritebackFailureKind)putDetails.push(esc(x.RtaWritebackFailureKind));
    if(x.RtaWritebackFailureMessage)putDetails.push(esc(x.RtaWritebackFailureMessage));
    putDetail=putDetails.join(' · ');
  }
  const putStep=lifecycleStage('Sent back to RTA',putState,putDetail,putTone);
  const batch=' · Batch '+esc(x.BatchId||'unknown');
  return '<section class="lifecycle-run"><div class="lifecycle-run-heading"><strong>Run '+(index+1)+batch+'</strong>'+
    '<span class="status-'+esc(x.Status)+'">'+esc(x.Status)+'</span></div>'+
    '<div class="lifecycle-track">'+received+'<span class="lifecycle-arrow" aria-hidden="true">›</span>'+
    sentStep+'<span class="lifecycle-arrow" aria-hidden="true">›</span>'+responseStep+
    '<span class="lifecycle-arrow" aria-hidden="true">›</span>'+busStep+
    '<span class="lifecycle-arrow" aria-hidden="true">›</span>'+putStep+'</div></section>';
}
async function toggleDetail(rowId,groupKey){
  const row=document.getElementById(rowId); const opening=!row.classList.contains('open');
  document.querySelectorAll('.expand-row.open').forEach(r=>r.classList.remove('open'));
  if(!opening){if(expandedRecordId===groupKey)expandedRecordId=null;return}
  expandedRecordId=groupKey;
  row.classList.add('open');
  await renderDetail(row,groupKey,renderGeneration,false);
}
function metricInfo(text){
  return '<details class="metric-info"><summary aria-label="More information">i</summary><span class="metric-info-popover">'+esc(text)+'</span></details>';
}
function renderRecordDetails(x){
  const validationFailure=x.Status==='Rejected'&&x.Reason==='InvalidApimResponseToken'
    ? '<div class="payload-note"><strong>APIM response rejected:</strong> response-token validation failed. The response was not processed and no RTA writeback was attempted.</div>'
    : '';
  const writebackFailure=x.Status==='WritebackFailed'
    ? '<div class="payload-note"><strong>Writeback failed:</strong> '+esc(writebackReasonText(x.Reason))+'</div>'
    : '';
  const rtaPayloads=x.RtaResponsePayloads||[];
  const rtaPayloadPanels=rtaPayloads.length
    ? rtaPayloads.map((payload,index)=>payloadPanel('Raw JSON received from RTA'+(rtaPayloads.length>1?' — page '+(index+1):''),payload)).join('')
    : payloadPanel('Raw JSON received from RTA',null);
  const rtaStatusPayloadPanel=payloadPanel('JSON sent back to RTA',x.RtaStatusPayload);
  return validationFailure+
    writebackFailure+
    '<div class="detail-grid">'+
      '<div class="card"><div class="label metric-label">Batch ID'+metricInfo('Identifier assigned to this processing batch/run. Use it to match related lifecycle events and logs.')+'</div><div class="id">'+esc(x.BatchId)+'</div></div>'+
      '<div class="card"><div class="label metric-label">Processed by'+metricInfo('The Project Pulse component that handled this run, such as the RTA Poller or Service Bus Worker.')+'</div><span class="tag '+esc(x.ProcessingRole||'Unknown')+'">'+esc(processorLabel(x.ProcessingRole))+'</span></div>'+
      '<div class="card"><div class="label metric-label">Claims in Batch'+metricInfo('Number of request records handled in this batch. Some timings, such as RTA pull, may be shared across the batch.')+'</div>'+esc(groupByBatch(items).find(b=>b.BatchId===x.BatchId)?.ClaimCount??1)+'</div>'+
      '<div class="card"><div class="label metric-label">Sent to APIM'+metricInfo('Time when Project Pulse sent the request to APIM. N/A means no send time was recorded for this run.')+'</div>'+(x.SentToApimAtUtc?new Date(x.SentToApimAtUtc).toLocaleString():'N/A')+'</div>'+
      '<div class="card"><div class="label metric-label">APIM Response'+metricInfo('Time when Project Pulse received APIM’s response. N/A means no response time was recorded.')+'</div>'+(x.ApimResponseAtUtc?new Date(x.ApimResponseAtUtc).toLocaleString():'N/A')+'</div>'+
      '<div class="card"><div class="label metric-label">Service Bus'+metricInfo('Time when a Service Bus event was recorded for this run. N/A means this run has no recorded Service Bus event.')+'</div>'+(x.BufferedToServiceBusAtUtc?new Date(x.BufferedToServiceBusAtUtc).toLocaleString():'N/A')+'</div>'+
    '</div>'+
    '<div class="timing-grid">'+
      '<div class="card"><div class="label metric-label">RTA Pull'+metricInfo('Time spent fetching and reading the pending request data from RTA. It is measured once for the poll and can cover multiple claims.')+'</div>'+durationLabel(x.RtaPullDurationMs)+'</div>'+
      '<div class="card"><div class="label metric-label">Translation'+metricInfo('Time to map the RTA request into the JSON sent to APIM.')+'</div>'+durationLabel(x.TranslationDurationMs)+'</div>'+
      '<div class="card"><div class="label metric-label">APIM Round Trip'+metricInfo('Elapsed time for the request to APIM and its response. This includes network time and APIM/backend processing.')+'</div>'+durationLabel(x.ApimRoundTripDurationMs)+'</div>'+
      '<div class="card"><div class="label metric-label">RTA Writeback'+metricInfo('Time spent sending the result/status update to RTA, including retries and retry delays when they occur.')+'</div>'+durationLabel(x.RtaWritebackDurationMs)+'</div>'+
      '<div class="card"><div class="label metric-label">Other Processing'+metricInfo('Total elapsed time minus the separately measured stages. It covers orchestration and other work or waiting that is not separately timed.')+'</div>'+durationLabel(x.OtherProcessingDurationMs)+'</div>'+
      '<div class="card"><div class="label metric-label">Total'+metricInfo('Elapsed time for this run from after the RTA response is read and parsed until the outcome is recorded. It is a per-run elapsed time, not the total time for all records.')+'</div>'+durationLabel(x.EndToEndDurationMs)+'</div>'+
    '</div>'+
    renderExchangeOutcomes(x)+
    (x.PayloadLoggingEnabled
      ? (x.PayloadMode==='PARTIAL' ? '<div class="payload-note">Partial payload mode: common identifiers and personal-name fields are masked.</div>' : '')+
        '<div class="payload-grid">'+rtaPayloadPanels+rtaStatusPayloadPanel+payloadPanel('JSON sent to APIM',x.ApimRequestPayload)+payloadPanel('JSON received from APIM',x.ApimResponsePayload)+'</div>'
      : '<div class="payload-note">Payload capture and display are disabled because REQUEST_HISTORY_PAYLOAD_MODE=OFF.</div>');

}
async function renderDetail(row,groupKey,renderId,restoreOnUpdate=false){
  const group=visibleGroups.get(groupKey);
  if(renderId!==renderGeneration||!row.isConnected)return;
  if(!group){row.querySelector('td').innerHTML='<div class="payload-note">This transaction is no longer in the loaded history window. Refresh to load it again.</div>';return}
  let details=detailCache.get(groupKey);
  if(!details){
    row.querySelector('td').innerHTML='<div class="muted">Loading lifecycle and run details...</div>';
    try{
      const responses=await Promise.all((group.AttemptItems||[]).map(async item=>{
        const response=await fetch('/requests/'+encodeURIComponent(item.RecordId),{cache:'no-store'});
        if(!response.ok)throw new Error('Could not load run details (HTTP '+response.status+').');
        return response.json();
      }));
      if(renderId!==renderGeneration||!row.isConnected)return;
      details=responses.sort((a,b)=>Date.parse(a.UpdatedAtUtc||a.CreatedAtUtc||0)-Date.parse(b.UpdatedAtUtc||b.CreatedAtUtc||0));
      detailCache.set(groupKey,details);
    }catch(error){
      if(renderId!==renderGeneration||!row.isConnected)return;
      row.querySelector('td').innerHTML='<div class="payload-note">Could not load transaction details: '+esc(error.message)+'</div>';
      if(restoreOnUpdate)restoreViewState(activeViewState);
      return;
    }
  }
  const orderedDetails=document.getElementById('runOrder')?.value==='desc'?details.slice().reverse():details;
  const runs=orderedDetails.map(x=>lifecycleRun(x,details.indexOf(x))).join('');
  const attemptDetails=orderedDetails.map(x=>{
    const index=details.indexOf(x);
    return '<details class="run-details" data-run-index="'+index+'"><summary>Run '+(index+1)+' diagnostics and payloads · '+esc(x.Status)+' · '+esc(x.BatchId)+'</summary>'+
      renderRecordDetails(x)+'</details>';
  }).join('');
  row.querySelector('td').innerHTML=
    '<div class="transaction-intro"><strong>'+esc(group.UniqueId)+'</strong> · '+details.length.toLocaleString()+' recorded run(s). '+
    'The timeline shows milestones Project Pulse stored; a missing outcome means no outcome was recorded for that stage.</div>'+
    runs+attemptDetails;
  const openIndices=openRunDetails.get(groupKey)||new Set();
  row.querySelectorAll('.run-details').forEach(detail=>{detail.open=openIndices.has(Number(detail.dataset.runIndex))});
  requestAnimationFrame(()=>{syncCopyButtonOffsets(row);if(restoreOnUpdate)restoreViewState(activeViewState)});
}
window.addEventListener('resize',()=>syncCopyButtonOffsets());
const timingThresholds={RtaPull:[1000,5000],Translation:[100,500],ApimRoundTrip:[1000,5000],RtaWriteback:[1000,5000],EndToEnd:[5000,15000]};
function timingTone(key,averageMs){
  if(averageMs===null||averageMs===undefined)return '';
  const [green,yellow]=timingThresholds[key];
  return averageMs<=green?'green':averageMs<=yellow?'yellow':'red';
}
function timingLabel(key){
  return {RtaPull:'RTA pull',Translation:'Translation',ApimRoundTrip:'APIM round trip',RtaWriteback:'RTA writeback',EndToEnd:'End-to-end'}[key];
}
function formatAverage(ms){
  if(ms===null||ms===undefined)return 'N/A';
  return ms>=1000?(ms/1000).toFixed(2)+' s':Math.round(ms)+' ms';
}
function formatWallTime(ms){
  if(ms===null||ms===undefined)return 'N/A';
  if(ms<60000)return (ms/1000).toFixed(1)+' sec';
  if(ms<3600000)return (ms/60000).toFixed(1)+' min';
  return (ms/3600000).toFixed(1)+' hr';
}
function setTimingTitle(label){
  document.getElementById('timingTitle').textContent='Average time per record run — '+label;
}
function onTimingRangeChange(){
  const range=document.getElementById('timingRange').value;
  const custom=document.getElementById('customTimingRange');
  const error=document.getElementById('timingRangeError');
  error.textContent='';
  custom.hidden=range!=='custom';
  if(range==='custom'){
    setTimingTitle('Custom range');
    return;
  }
  const label={all:'All time','7d':'Last 7 days','30d':'Last 30 days','365d':'Last year'}[range];
  setTimingTitle(label);
  void loadAverages();
}
function applyCustomTimingRange(){
  const fromValue=document.getElementById('timingFrom').value;
  const toValue=document.getElementById('timingTo').value;
  const error=document.getElementById('timingRangeError');
  if(!fromValue||!toValue){
    error.textContent='Choose both a start and end date/time.';
    return;
  }
  const from=new Date(fromValue),to=new Date(toValue);
  if(Number.isNaN(from.getTime())||Number.isNaN(to.getTime())||from>to){
    error.textContent='The start date/time must be before the end date/time.';
    return;
  }
  error.textContent='';
  setTimingTitle(from.toLocaleString()+' – '+to.toLocaleString());
  void loadAverages();
}
function timingAveragesUrl(){
  const range=document.getElementById('timingRange').value;
  if(range!=='custom')return '/requests/averages?range='+encodeURIComponent(range);
  const from=document.getElementById('timingFrom').value;
  const to=document.getElementById('timingTo').value;
  if(!from||!to)return null;
  const fromDate=new Date(from),toDate=new Date(to);
  if(Number.isNaN(fromDate.getTime())||Number.isNaN(toDate.getTime())||fromDate>toDate)return null;
  const query=new URLSearchParams({range:'custom',fromUtc:fromDate.toISOString(),toUtc:toDate.toISOString()});
  return '/requests/averages?'+query.toString();
}
async function loadAverages(){
  const url=timingAveragesUrl();
  if(!url){
    document.getElementById('timingAverages').innerHTML='<span class="muted">Choose a valid custom date/time range to calculate averages.</span>';
    document.getElementById('timingDiagnostics').textContent='Select both dates and apply the custom range.';
    document.getElementById('timingUpdated').textContent='Waiting for range';
    return;
  }
  const requestId=++averagesRequestId;
  averagesLoading=true;
  const container=document.getElementById('timingAverages');
  const updated=document.getElementById('timingUpdated');
  try{
    const throughputUrl=url.replace('/requests/averages','/requests/throughput');
    const [response,throughputResponse]=await Promise.all([
      fetch(url,{cache:'no-store'}),
      fetch(throughputUrl,{cache:'no-store'})
    ]);
    if(!response.ok)throw new Error('HTTP '+response.status);
    if(!throughputResponse.ok)throw new Error('Throughput HTTP '+throughputResponse.status);
    const [averages,throughput]=await Promise.all([response.json(),throughputResponse.json()]);
    if(requestId!==averagesRequestId)return;
    const keys=['RtaPull','Translation','ApimRoundTrip','RtaWriteback','EndToEnd'];
    container.innerHTML=keys.map(key=>{
      const metric=averages[key]||{};
      const count=Number(metric.SampleCount||0);
      return '<div class="timing-average-card '+timingTone(key,metric.AverageMs)+'">'+
        '<div class="timing-average-label">'+timingLabel(key)+'</div>'+
        '<div class="timing-average-value">'+formatAverage(metric.AverageMs)+'</div>'+
        '<div class="timing-average-count">'+count.toLocaleString()+' record run'+(count===1?'':'s')+'</div>'+
      '</div>';
    }).join('');
    const throughputElement=document.getElementById('timingThroughput');
    if(Number(throughput.PollCount||0)===0){
      throughputElement.textContent='No completed RTA poll runs with records were found in this time range.';
    }else{
      const recordCount=Number(throughput.RecordCount||0);
      const pollCount=Number(throughput.PollCount||0);
      const elapsed=throughput.ObservedWallTimeMs;
      const rate=throughput.RecordsPerMinute;
      throughputElement.textContent='Observed RTA throughput: '+recordCount.toLocaleString()+' records across '+pollCount.toLocaleString()+' completed poll(s) over '+formatWallTime(elapsed)+' wall time'+
        (rate===null||rate===undefined?'': ' ('+Number(rate).toLocaleString(undefined,{maximumFractionDigits:0})+' records/minute)')+
        '. This uses clock time from the first record receipt to the last poll completion, so concurrent work is not added together. Idle gaps between polls are included; later Service Bus replays are not.';
    }
    const failedCount=Number(averages.RtaStatusPutFailureBatchCount||0);
    document.getElementById('timingDiagnostics').textContent=failedCount
      ? failedCount.toLocaleString()+' record run'+(failedCount===1?'':'s')+' in this time window ended with an RTA status PUT failure. The writeback average can include retries and backoff; use the record correlation ID in Project Pulse logs to see observed statuses or exceptions.'
      : 'No record runs in this time window are currently marked WritebackFailed. A high writeback average can still include slow successful PUTs or retries that eventually succeeded.';
    updated.textContent='Calculated '+new Date(averages.CalculatedAtUtc).toLocaleTimeString();
  }catch(error){
    if(requestId!==averagesRequestId)return;
    container.innerHTML='<span class="muted">Could not load averages: '+esc(error.message)+'</span>';
    document.getElementById('timingDiagnostics').textContent='Diagnostic summary unavailable.';
    updated.textContent='Unavailable';
  }finally{
    if(requestId===averagesRequestId)averagesLoading=false;
  }
}
function formatQueueAge(seconds){
  if(seconds===null||seconds===undefined)return 'N/A';
  const value=Math.max(0,Number(seconds));
  if(value<60)return Math.round(value)+' sec';
  if(value<3600)return (value/60).toFixed(1)+' min';
  if(value<86400)return (value/3600).toFixed(1)+' hr';
  return (value/86400).toFixed(1)+' days';
}
// Keep synthetic checks out of the claim history arrays and counters.
let docmpProbeLoading=false;
const docmpProbeNodes=new Map();
function probeText(parent,tag,text,css){
  const node=document.createElement(tag);
  if(css)node.className=css;
  node.textContent=text;
  parent.appendChild(node);
  return node;
}
function probeValue(value){return value===null||value===undefined?'Not available':String(value)}
function probeYesNo(value){return value===null||value===undefined?'Not evaluated':value?'Yes':'No'}
function newDocmpProbe(item){
  const a=item.Attempt, result=a.Result;
  const node=document.createElement('details');node.className='docmp-probe';
  const outcome=a.Healthy?'PASSED':a.PostAttempted?'FAILED':'NOT SENT';
  probeText(node,'summary',new Date(a.CompletedUtc).toLocaleString()+' | '+outcome+' | '+item.Role+
    ' | HTTP '+probeValue(a.TransportStatus)+' | JSON status '+probeValue(result?.JsonStatus)+' | '+a.Reason);
  const meta=probeText(node,'div','', 'docmp-probe-meta');
  probeText(meta,'div','Expected: errorCode='+a.ExpectedErrorCode+'; JSON status='+a.ExpectedStatus);
  probeText(meta,'div','Returned: errorCode='+probeValue(result?.ErrorCode)+'; JSON status='+probeValue(result?.JsonStatus));
  probeText(meta,'div','Response token present: '+probeYesNo(result?.ResponseTokenPresent)+' | Valid: '+probeYesNo(result?.ResponseTokenValid)+
    ' | Backend unavailable marker: '+probeYesNo(result?.UnavailableMarker));
  probeText(meta,'div','POST attempted: '+probeYesNo(a.PostAttempted)+' | Shared state updated: '+probeYesNo(item.SharedStateUpdated)+
    ' | '+durationLabel(Date.parse(a.CompletedUtc)-Date.parse(a.StartedUtc)));
  if(a.GatewayStatus!==null&&a.GatewayStatus!==undefined)probeText(meta,'div','APIM gateway health HTTP: '+a.GatewayStatus+' (DOCMP POST not sent)');
  if(a.Endpoint)probeText(meta,'div','Endpoint: '+a.Endpoint);
  probeText(meta,'div','Incident: '+item.IncidentId+' | Correlation: '+a.CorrelationId);
  if(a.ErrorType)probeText(meta,'div','Transport error: '+a.ErrorType);
  const bodies=probeText(node,'div','Open to load request/response bodies.', 'docmp-probe-bodies');
  let loaded=false, busy=false;
  node.addEventListener('toggle',async()=>{
    if(!node.open||loaded||busy)return;busy=true;
    bodies.textContent='Loading probe bodies...';
    try{
      const response=await fetch('/requests/docmp-probes/'+encodeURIComponent(item.Id),{cache:'no-store'});
      if(!response.ok)throw new Error('HTTP '+response.status);
      const detail=await response.json(), d=detail.Item.Attempt;
      bodies.textContent='';
      const body=(label,value,truncated,redacted,missing)=>{
        const panel=probeText(bodies,'div','');
        probeText(panel,'h3',label+(truncated?' (truncated at 16,000 characters)':'')+(redacted?' (credentials redacted)':''));
        probeText(panel,'pre',value===null||value===undefined?missing:value===''?'(Empty body)':value);
      };
      // Render as literal text even if the upstream returns HTML or malicious markup.
      body('Sent synthetic request (POST attempted)',detail.RequestBody,d.RequestTruncated,d.RequestRedacted,'No request body was sent.');
      body('Received response',detail.ResponseBody,d.ResponseTruncated,d.ResponseRedacted,'No response body was received.');
      loaded=true;
    }catch(error){bodies.textContent='Could not load probe bodies: '+error.message+'. Reopen to retry.'}
    finally{busy=false}
  });
  return node;
}
function setDocmpProbeVisibility(hidden){
  const content=document.getElementById('docmpProbeContent');
  const button=document.getElementById('docmpProbeToggle');
  content.hidden=hidden;
  button.textContent=hidden?'Show DOCMP probes':'Hide DOCMP probes';
  button.setAttribute('aria-expanded',String(!hidden));
}
function toggleDocmpProbeHistory(){
  const hidden=!document.getElementById('docmpProbeContent').hidden;
  setDocmpProbeVisibility(hidden);
  try{localStorage.setItem('projectPulse.requests.docmpProbesHidden',String(hidden))}catch{}
  if(!hidden)void loadDocmpProbeHistory();
}
async function loadDocmpProbeHistory(){
  if(docmpProbeLoading||document.getElementById('docmpProbeContent').hidden)return;docmpProbeLoading=true;
  const status=document.getElementById('docmpProbeStatus'), list=document.getElementById('docmpProbeList');
  try{
    const response=await fetch('/requests/docmp-probes',{cache:'no-store'});
    if(!response.ok)throw new Error('HTTP '+response.status);
    const probes=await response.json();
    if(document.getElementById('docmpProbeContent').hidden)return;
    const ids=new Set(probes.map(item=>item.Id));
    for(const [id,node] of docmpProbeNodes)if(!ids.has(id)){node.remove();docmpProbeNodes.delete(id)}
    // Preserve expanded bodies across refreshes; add only newly completed probes.
    for(let i=0;i<probes.length;i++){
      const item=probes[i];
      if(!docmpProbeNodes.has(item.Id))docmpProbeNodes.set(item.Id,newDocmpProbe(item));
      const node=docmpProbeNodes.get(item.Id);
      if(list.children[i]!==node)list.insertBefore(node,list.children[i]||null);
    }
    status.textContent=probes.length?probes.length+' most recent probe(s), newest first. Up to 50 retained.':
      'No DOCMP health probes recorded yet. Probes run during an integration outage.';
  }catch(error){status.textContent='Could not load DOCMP health probes: '+error.message+'. Displayed results may be stale.'}
  finally{docmpProbeLoading=false}
}
async function loadServiceBusHealth(){
  const requestedAt=Date.now();
  if(serviceBusHealthLoading||requestedAt-serviceBusHealthLastFetch<15000)return;
  serviceBusHealthLoading=true;
  serviceBusHealthLastFetch=requestedAt;
  const updated=document.getElementById('serviceBusHealthUpdated');
  const errorElement=document.getElementById('serviceBusHealthError');
  try{
    const response=await fetch('/requests/servicebus-health',{cache:'no-store'});
    const snapshot=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(snapshot.detail||snapshot.title||'HTTP '+response.status);
    document.getElementById('serviceBusPending').textContent=Number(snapshot.PendingMessageCount||0).toLocaleString();
    document.getElementById('serviceBusActive').textContent=Number(snapshot.ActiveMessageCount||0).toLocaleString();
    document.getElementById('serviceBusScheduled').textContent=Number(snapshot.ScheduledMessageCount||0).toLocaleString();
    document.getElementById('serviceBusDeadLetter').textContent=Number(snapshot.DeadLetterMessageCount||0).toLocaleString();
    document.getElementById('serviceBusAverageAge').textContent=formatQueueAge(snapshot.AverageAgeSeconds);
    document.getElementById('serviceBusOldestAge').textContent=formatQueueAge(snapshot.OldestAgeSeconds);
    document.getElementById('serviceBusYoungestAge').textContent=formatQueueAge(snapshot.YoungestAgeSeconds);
    document.getElementById('serviceBusAgeSampleCount').textContent=Number(snapshot.AgeSampleCount||0).toLocaleString();
    const originalCount=Number(snapshot.OriginalQueueTimestampSampleCount||0);
    const sampleCount=Number(snapshot.AgeSampleCount||0);
    document.getElementById('serviceBusAgeNote').textContent=
      'Age is sampled from up to 100 active messages in '+(snapshot.QueueName||'the configured queue')+
      '. Scheduled retries are counted separately. '+originalCount.toLocaleString()+' of '+sampleCount.toLocaleString()+
      ' sampled messages had an original queue timestamp; older messages use their current enqueue time.';
    errorElement.hidden=true;
    updated.textContent='Updated '+new Date(snapshot.CheckedAtUtc).toLocaleTimeString();
  }catch(error){
    errorElement.textContent='Queue metrics unavailable: '+error.message;
    errorElement.hidden=false;
    updated.textContent='Unavailable';
  }finally{
    serviceBusHealthLoading=false;
  }
}
function queueSearch(){
  if(searchTimer)clearTimeout(searchTimer);
  searchTimer=setTimeout(()=>void load(),300);
}
function historyRangeLabel(){
  return {'5m':'the last 5 minutes','1h':'the last hour','24h':'the last 24 hours','7d':'the last week','all':'all time'}[document.getElementById('historyRange').value]||'the selected time period';
}
function changeHistoryRange(){
  historyTotalCount=null;
  rangeStartUtc=null;
  void load();
}
function historyUrl(pageToken=null){
  const params=new URLSearchParams({limit:document.getElementById('historyPageSize').value,range:document.getElementById('historyRange').value});
  if(activeSearch)params.set('search',activeSearch);
  if(pageToken)params.set('pageToken',pageToken);
  if(pageToken&&rangeStartUtc)params.set('fromUtc',rangeStartUtc);
  return '/requests?'+params.toString();
}
function historyStatusText(){
  const count=historyTotalCount===null?'…':historyTotalCount.toLocaleString();
  const searchSuffix=activeSearch?' matching "'+activeSearch+'"':'';
  return 'Showing '+groupByUniqueId(items).length.toLocaleString()+' transaction(s) from '+items.length.toLocaleString()+' loaded history record(s), of '+count+' history record(s) in '+historyRangeLabel()+searchSuffix+(nextPageToken?' · load more to include older runs':'');
}
async function requestPoll(){
  const button=document.getElementById('pollNowButton');
  const status=document.getElementById('pollStatus');
  if(!button||!status)return;
  button.disabled=true;
  status.textContent='Requesting an immediate poll...';
  try{
    const response=await fetch('/requests/poll',{
      method:'POST',
      cache:'no-store',
      headers:{'X-Requested-With':'XMLHttpRequest'}
    });
    const result=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(result.error||'Poll request returned HTTP '+response.status);
    status.textContent=result.alreadyQueued
      ? 'A manual poll is already queued.'
      : 'Poll queued; it will start after the current cycle, if one is running.';
  }catch(error){
    status.textContent='Could not queue poll: '+error.message;
  }finally{
    button.disabled=false;
  }
}
async function testServiceBus(){
  const button=document.getElementById('serviceBusTestButton');
  const status=document.getElementById('serviceBusTestStatus');
  if(!button||!status)return;
  button.disabled=true;
  status.textContent='Sending a diagnostic message...';
  try{
    const response=await fetch('/requests/servicebus-test',{
      method:'POST',
      cache:'no-store',
      headers:{'X-Requested-With':'XMLHttpRequest'}
    });
    const result=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(result.message||result.error||'Service Bus test returned HTTP '+response.status);
    status.textContent='Sent to '+result.queue+' · Test ID '+result.testId+' · check SERVICEBUS logs for receipt.';
  }catch(error){
    status.textContent='Service Bus test failed: '+error.message;
  }finally{
    button.disabled=false;
  }
}
async function waitForCleanup(operationId){
  const progress=document.getElementById('cleanupProgress');
  const bar=document.getElementById('cleanupProgressBar');
  const label=document.getElementById('cleanupProgressLabel');
  progress.hidden=false;
  while(true){
    const response=await fetch('/requests/cleanup/'+encodeURIComponent(operationId),{cache:'no-store'});
    const operation=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(operation.error||'Progress check returned HTTP '+response.status);
    const percent=Math.max(0,Math.min(100,Number(operation.progressPercent||0)));
    bar.value=percent;
    const processed=Number(operation.processedItems||0);
    const total=Number(operation.totalItems||0);
    const deletedRecords=Number(operation.deletedRecords||0);
    const deletedPayloads=Number(operation.deletedPayloadBlobs||0);
    label.textContent=operation.phase
      +(total?' · '+processed.toLocaleString()+' of '+total.toLocaleString()+' cleanup items':' · preparing')
      +' · '+deletedRecords.toLocaleString()+' history records removed'
      +' · '+deletedPayloads.toLocaleString()+' payload files deleted'
      +' · '+percent+'%';
    if(operation.status==='Completed'){
      bar.value=100;
      return operation;
    }
    if(operation.status==='Failed')throw new Error(operation.error||'Cleanup failed.');
    await new Promise(resolve=>setTimeout(resolve,900));
  }
}
async function deleteHistory(){
  const button=document.getElementById('cleanupButton');
  const rangeSelect=document.getElementById('cleanupRange');
  const status=document.getElementById('cleanupStatus');
  const range=rangeSelect.value;
  const rangeLabel={ '24h':'the last 24 hours','7d':'the last week','30d':'the last 30 days','all':'all history' }[range];
  const progress=document.getElementById('cleanupProgress');
  const bar=document.getElementById('cleanupProgressBar');
  button.disabled=true;
  rangeSelect.disabled=true;
  progress.hidden=true;
  bar.value=0;
  status.textContent='Checking matching history…';
  try{
    const previewResponse=await fetch('/requests/cleanup/preview?range='+encodeURIComponent(range),{cache:'no-store'});
    const preview=await previewResponse.json().catch(()=>({}));
    if(!previewResponse.ok)throw new Error(preview.error||'Preview returned HTTP '+previewResponse.status);
    const count=Number(preview.count||0);
    if(count===0){
      status.textContent='No records match '+rangeLabel+'.';
      return;
    }
    const confirmation='Permanently delete '+count.toLocaleString()+' request-history record(s) created in '+rangeLabel+'? Their payloads will also be removed when no remaining record uses them.';
    if(!window.confirm(confirmation)){
      status.textContent='Deletion cancelled.';
      return;
    }
    if(range==='all'&&window.prompt('Type DELETE ALL to confirm removing all request history.')!=='DELETE ALL'){
      status.textContent='Deletion cancelled.';
      return;
    }
    status.textContent='Starting history cleanup…';
    const response=await fetch('/requests?range='+encodeURIComponent(range),{
      method:'DELETE',
      cache:'no-store',
      headers:{'X-Requested-With':'XMLHttpRequest'}
    });
    const operation=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(operation.error||'Delete returned HTTP '+response.status);
    const result=await waitForCleanup(operation.operationId);
    status.textContent='Deleted '+Number(result.deletedRecords||0).toLocaleString()+' record(s); removed '+Number(result.deletedPayloadBlobs||0).toLocaleString()+' payload file(s).'+(result.payloadCleanupFailures?' '+result.payloadCleanupFailures+' payload file(s) could not be removed.':'');
    detailCache.clear();
    await load();
  }catch(error){
    status.textContent='Could not delete history: '+error.message;
  }finally{
    button.disabled=false;
    rangeSelect.disabled=false;
  }
}
let autoCleanupSavedEnabled=false;
async function loadAutoCleanupSettings(){
  const status=document.getElementById('autoCleanupStatus');
  try{
    const response=await fetch('/requests/auto-cleanup',{cache:'no-store'});
    const settings=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(settings.error||'Settings returned HTTP '+response.status);
    autoCleanupSavedEnabled=Boolean(settings.Enabled);
    document.getElementById('autoCleanupEnabled').checked=autoCleanupSavedEnabled;
    document.getElementById('autoCleanupRetention').value=Number(settings.RetentionMinutes||10);
    document.getElementById('autoCleanupInterval').value=Number(settings.CheckIntervalMinutes||10);
    status.textContent=autoCleanupSavedEnabled?'Enabled; saved settings apply across app roles.':'Off; no automatic records will be deleted.';
  }catch(error){
    status.textContent='Could not load automatic cleanup settings: '+error.message;
  }
}
async function saveAutoCleanupSettings(){
  const button=document.getElementById('autoCleanupSave');
  const checkbox=document.getElementById('autoCleanupEnabled');
  const status=document.getElementById('autoCleanupStatus');
  const enabled=checkbox.checked;
  const retentionMinutes=Number(document.getElementById('autoCleanupRetention').value);
  const checkIntervalMinutes=Number(document.getElementById('autoCleanupInterval').value);
  if(!Number.isInteger(retentionMinutes)||retentionMinutes<1||retentionMinutes>525600||
     !Number.isInteger(checkIntervalMinutes)||checkIntervalMinutes<1||checkIntervalMinutes>1440){
    status.textContent='Use a retention age from 1 minute to 365 days and a check interval from 1 minute to 24 hours.';
    return;
  }
  if(enabled&&!autoCleanupSavedEnabled&&!window.confirm(
    'Enable automatic permanent deletion? Request history and poll details older than '+retentionMinutes+
    ' minute(s), plus unreferenced payload files, will be deleted. This setting applies across both app roles.')){
    checkbox.checked=autoCleanupSavedEnabled;
    status.textContent='Automatic cleanup was not enabled.';
    return;
  }
  button.disabled=true;
  status.textContent='Saving automatic cleanup settings…';
  try{
    const response=await fetch('/requests/auto-cleanup',{
      method:'PUT',
      cache:'no-store',
      headers:{'Content-Type':'application/json','X-Requested-With':'XMLHttpRequest'},
      body:JSON.stringify({Enabled:enabled,RetentionMinutes:retentionMinutes,CheckIntervalMinutes:checkIntervalMinutes})
    });
    const settings=await response.json().catch(()=>({}));
    if(!response.ok)throw new Error(settings.error||'Save returned HTTP '+response.status);
    autoCleanupSavedEnabled=Boolean(settings.Enabled);
    checkbox.checked=autoCleanupSavedEnabled;
    status.textContent=autoCleanupSavedEnabled
      ? 'Enabled. Records older than '+settings.RetentionMinutes+' minute(s) are removed; checks run every '+settings.CheckIntervalMinutes+' minute(s).'
      : 'Off; no automatic records will be deleted.';
  }catch(error){
    checkbox.checked=autoCleanupSavedEnabled;
    status.textContent='Could not save automatic cleanup settings: '+error.message;
  }finally{
    button.disabled=false;
  }
}
async function load(){
  if(loading)return; loading=true;
  void loadServiceBusHealth();
  void loadDocmpProbeHistory();
  void loadAverages();
  const status=document.getElementById('status');
  activeSearch=document.getElementById('search').value.trim().slice(0,200);
  status.textContent=activeSearch?'Searching all request history...':'Loading recent activity...';
  detailCache.clear(); nextPageToken=null;
  try{
    const r=await fetch(historyUrl(),{cache:'no-store'});
    if(!r.ok)throw new Error('Request history returned HTTP '+r.status);
    items=await r.json(); nextPageToken=r.headers.get('X-Next-Page-Token');
    const totalHeader=r.headers.get('X-Total-Count');
    historyTotalCount=totalHeader===null?null:Number(totalHeader);
    rangeStartUtc=r.headers.get('X-Range-Start-Utc');
    status.textContent=historyStatusText();
    render();
  }catch(error){status.textContent='Could not load request history: '+error.message}
  finally{
    loading=false;
    document.getElementById('loadMoreButton').hidden=!nextPageToken;
    if(document.getElementById('search').value.trim().slice(0,200)!==activeSearch)void load();
  }
}
async function loadMore(){
  if(loading||!nextPageToken)return; loading=true;
  const button=document.getElementById('loadMoreButton'); button.disabled=true; button.textContent='Loading...';
  try{
    const r=await fetch(historyUrl(nextPageToken),{cache:'no-store'});
    if(!r.ok)throw new Error('Request history returned HTTP '+r.status);
    const more=await r.json(); items=items.concat(more); nextPageToken=r.headers.get('X-Next-Page-Token');
    document.getElementById('status').textContent=historyStatusText();
    render();
  }catch(error){document.getElementById('status').textContent='Could not load more history: '+error.message}
  finally{
    loading=false;button.disabled=false;button.textContent='Load more';button.hidden=!nextPageToken;
    if(document.getElementById('search').value.trim().slice(0,200)!==activeSearch)void load();
  }
}
document.querySelectorAll('th[data-key]').forEach(th=>th.addEventListener('click',()=>{const k=th.dataset.key;if(sortKey===k)sortDir=sortDir==='asc'?'desc':'asc';else{sortKey=k;sortDir='asc'}render()}));
function changePageSize(){
  try{localStorage.setItem('projectPulse.requests.pageSize',document.getElementById('historyPageSize').value)}catch{}
  historyTotalCount=null;
  rangeStartUtc=null;
  void load();
}
function changeRunOrder(){
  try{localStorage.setItem('projectPulse.requests.runOrder',document.getElementById('runOrder').value)}catch{}
  if(!expandedRecordId)return;
  activeViewState=captureViewState();
  const row=Array.from(document.querySelectorAll('.expand-row.open')).find(x=>x.dataset.groupKey===expandedRecordId);
  if(row)void renderDetail(row,expandedRecordId,renderGeneration,true);
}
function restoreRequestPreferences(){
  try{
    setDocmpProbeVisibility(localStorage.getItem('projectPulse.requests.docmpProbesHidden')==='true');
    const pageSize=localStorage.getItem('projectPulse.requests.pageSize');
    if(['100','200','300'].includes(pageSize))document.getElementById('historyPageSize').value=pageSize;
    const runOrder=localStorage.getItem('projectPulse.requests.runOrder');
    if(['asc','desc'].includes(runOrder))document.getElementById('runOrder').value=runOrder;
    const refreshInterval=localStorage.getItem('projectPulse.requests.refreshSeconds');
    if(['5','10','30','60','300'].includes(refreshInterval))document.getElementById('refreshInterval').value=refreshInterval;
  }catch{}
}
function setRefreshRate(){
  const seconds=Number(document.getElementById('refreshInterval').value);
  try{localStorage.setItem('projectPulse.requests.refreshSeconds',String(seconds))}catch{}
  if(refreshTimer)clearInterval(refreshTimer);
  refreshTimer=setInterval(load,seconds*1000);
}
restoreRequestPreferences(); load(); setRefreshRate(); void loadAutoCleanupSettings();
</script>
</body>
</html>
""";
}

