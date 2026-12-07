Chrome/Edge extensions
======================

EcoBrowse loads *unpacked* extensions only (WebView2 limitation).

Two ways to install:
  1. UI: toolbar -> "EXT" -> "Cai tu thu muc..." and pick the folder that
     contains manifest.json.
  2. UI: toolbar -> "EXT" -> "Cai tu Chrome Web Store..." and paste the
     32-character extension ID.

Notes
-----
* Extensions that need icons/popups/side panels get a popup window from
  EcoBrowse, but not a browser toolbar badge.
* Only install extensions you trust: content scripts run inside every page
  you open.
* Extensions are stored in %LOCALAPPDATA%\EcoBrowse\extensions\<id>.
