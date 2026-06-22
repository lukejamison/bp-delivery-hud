# BP Delivery HUD

A lightweight Windows desktop overlay for pharmacy staff working in PioneerRx. Shows today's delivery status at a glance and opens the full delivery dashboard in a native WebView2 shell.

Built from the [BP Delivery HUD — Windows Application Build Spec](https://app.notion.com/p/3782bc22f56f81edb84dc2e127c5e94f).

## Features

- **HUD overlay** — Always-on-top, bottom-right, visible only when PioneerRx is foreground
- **Hover expand** — Compact summary expands to show individual deliveries without stealing focus (`WS_EX_NOACTIVATE`)
- **Dashboard shell** — Native window with WebView2, no browser chrome
- **Back to PioneerRx** — Native button and JS bridge call `SetForegroundWindow()` on PioneerRx
- **Live data** — Polls `POST /v1/sales/search` on the [Bridge API](https://delivery.bushardspharmacy.com)

## Requirements

- Windows 10/11
- .NET 8 SDK
- WebView2 Runtime (pre-installed on Windows 11)

## HUD position

**Option A — built-in picker (easiest)**

1. Right-click the system tray icon → **Pick HUD Position...**
2. Move the crosshair to the **top-left corner** of where you want the compact HUD
3. Click once — coordinates are saved to `appsettings.json` as `HudX` / `HudY`

Or run standalone:

```powershell
dotnet run --project BPDeliveryHUD -- --pick-position
```

**Option B — paste coordinates manually**

Add to `appsettings.json`:

```json
{
  "HudX": 1520,
  "HudY": 980
}
```

When `HudX` and `HudY` are set, they override the bottom-right margin defaults.

## Setup

1. Open `BPDeliveryHUD/appsettings.json`
2. Set your Bridge API key:

```json
{
  "ApiKey": "your-bridge-api-key",
  "EmployeeId": "LJ",
  "DashboardUrl": "https://deliveryadmin.bushardspharmacy.com/",
  "ApiBaseUrl": "https://delivery.bushardspharmacy.com"
}
```

3. Build and run:

```powershell
dotnet run --project BPDeliveryHUD
```

## Web dashboard bridge

From the web dashboard, staff can return to PioneerRx with:

```javascript
await window.chrome.webview.hostObjects.bridge.FocusPioneerRx();
```

## Publish (single-file)

```powershell
dotnet publish BPDeliveryHUD -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

Output: `BPDeliveryHUD/bin/Release/net8.0-windows/win-x64/publish/BPDeliveryHUD.exe`

## Architecture

```
Program.cs              Entry point, system tray, app lifecycle
HudOverlayForm.cs       HUD overlay (compact/expanded, locked position)
DashboardShellForm.cs   WebView2 dashboard shell
PioneerWatcher.cs       Foreground window detection (1s poll)
NativeMethods.cs          Win32 P/Invoke
BridgeObject.cs         Host object exposed to WebView2 JS
DeliveryApiService.cs   Bridge API polling
```

## Open questions (from spec)

- Confirm the production dashboard URL (`deliveryadmin.bushardspharmacy.com` is assumed)
- Cloudflare Access auth for the dashboard WebView2 session?
- System tray-only when PioneerRx is closed vs exit entirely (currently stays in tray)
