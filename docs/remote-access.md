# Remote access (Tailscale)

By default the app is only reachable on your home network. To use it from phones while away — without
opening anything to the internet — add the optional **Tailscale** service. Only devices signed in to your
private network ("tailnet") can reach the app, and Tailscale gives it a real HTTPS certificate, so phones
don't need the Caddy root certificate and the app can be installed to the home screen.

Tailscale's free Personal plan (non-commercial) currently allows 6 users with unlimited devices; check
[tailscale.com/pricing](https://tailscale.com/pricing) for the latest limits.

## Set up

1. **Create a Tailscale account** at [login.tailscale.com](https://login.tailscale.com) (sign in with Google,
   Apple, Microsoft or GitHub). This creates your tailnet.
2. **Turn on HTTPS:** in the admin console open **DNS**, make sure **MagicDNS** is enabled, then click
   **Enable HTTPS** (under *HTTPS Certificates*).
3. **Create an auth key:** **Settings → Keys → Generate auth key**. A one-time key is fine; the device stays
   registered afterwards. Copy the `tskey-auth-…` value.
4. **Edit `.env`:**
   ```env
   COMPOSE_PROFILES=tailscale
   TS_AUTHKEY=tskey-auth-xxxxxxxxxxxx
   TS_HOSTNAME=gates
   ```
5. **Start it:** `docker compose up -d`. Check it joined with `docker compose logs tailscale`. The app is now at
   `https://gates.<your-tailnet>.ts.net` (shown in the admin console under **Machines**). The first visit can take
   a few seconds while the certificate is issued.
6. **Disable key expiry** for the `gates` machine in the admin console (… menu → *Disable key expiry*) so it
   never drops off the tailnet.

After the first start you can remove `TS_AUTHKEY` from `.env`; the login is kept in the `tailscale-state` volume.

## Adding family members

- **Each person with their own account (up to the plan's user limit):** in the admin console use
  **Users → Invite users**. They install the Tailscale app on their phone, sign in, and open
  `https://gates.<your-tailnet>.ts.net`.
- **Kids' or shared devices:** you can sign a device in with your own account — it then belongs to you.
- **Removing access:** delete the device or user in the admin console; they can no longer reach the app.

Tip: add the app to each phone's home screen (Share → *Add to Home Screen* on iPhone, ⋮ → *Install app* on
Android) once it's open over the `ts.net` address.

## Locking things down further (optional)

By default every device in your tailnet can reach every other device. If your tailnet also contains other
machines, use **Access controls** in the admin console so family members can only reach `gates` on port 443.

## Using Headscale instead (fully self-hosted)

[Headscale](https://github.com/juanfont/headscale) is an open-source replacement for Tailscale's coordination
server; family members still use the normal Tailscale apps (pointed at your server). Trade-offs:

- Your Headscale server must be reachable from the internet (router port forward + a DNS name, or a small VPS).
- Tailscale Serve's automatic `ts.net` HTTPS certificates are not available, so keep using Caddy's local
  certificate (install the root CA on each phone, see [installation](installation.md)) and add the tailnet
  IP/name to `FO_HOSTNAMES`.

To join this service to a Headscale server, set in `.env`:

```env
COMPOSE_PROFILES=tailscale
TS_AUTHKEY=<pre-auth key from: headscale preauthkeys create --user family>
TS_EXTRA_ARGS=--login-server=https://headscale.example.com
```
