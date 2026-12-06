# TV app

**TV** is the hub's second app, next to **Planner** (calendar, chores, meals and the rest), with **Music** to
come. Switch between them with the tabs next to the menu button in the top bar. It plays:

- **Free live TV.** Public broadcasters, news, and free ad-supported channels (Pluto TV, Xumo and many more) that their
  owners stream publicly. There's a TV guide for about 330 of the US channels.
- **Free classic movies.** Thousands of public-domain films from the [Internet Archive](https://archive.org/details/feature_films).
  Parents tap *Add to library* and the server downloads them.
- **Your own movies, shows and music.** Copy files into the media folder.

Everyone watches as themselves: their own *Continue watching*, their own *Next episodes*, and limits that parents
set (highest rating, live TV on/off). The kitchen screen uses a shared **Family** profile when nobody is logged in.

## How it works

```
 phone / kitchen screen ──https──► Caddy ──► app ──┬──► jellyfin ──► free channels on the internet
                                                   │        │   └──► media folder (FO_MEDIA_DIR, read-only)
                                                   │        └──────► epg (TV guide, refreshed nightly)
                                                   └──► Internet Archive (free movie downloads → media folder)
                                     [optional: jellyfin, epg and downloads leave through a VPN (gluetun)]
```

- **[Jellyfin](https://jellyfin.org/)** is a free, open-source media server. It does the heavy lifting: it organizes
  libraries, fetches posters, records who watched what, and converts video so every browser can play it. **You never
  see it.** The app completes its setup wizard on first start with a random admin password, creates the Movies,
  Shows and Music libraries, adds the free channel lists and the guide, and makes a hidden Jellyfin user for each
  family member the first time they watch. All of those passwords and keys are stored encrypted, like the calendar
  passwords.
- **Video always flows through the app.** Jellyfin isn't reachable from your network (no ports, no Caddy route).
  The app checks who's watching, adds their Jellyfin login on the server side, and passes the video along, so
  Jellyfin logins never reach a browser. Live channels are always fetched by the server, never by family devices.
- **No tracking.** Jellyfin has no telemetry and needs no account. The TV guide comes from
  [iptv-org/epg](https://github.com/iptv-org/epg), which runs on your server. The channel lists come from
  [iptv-org](https://github.com/iptv-org/iptv), a public list of streams their owners make freely available. It stores
  no video and has carried no adult channels since 2024.

## Turn it on

1. In `.env`, add `watch` (the TV app's code name) to `COMPOSE_PROFILES` (comma-separated, e.g. `tailscale,watch`) and choose the media
   folder:
   ```env
   COMPOSE_PROFILES=tailscale,watch
   FO_MEDIA_DIR=./media
   ```
   A big drive is a good idea for movies, e.g. `FO_MEDIA_DIR=/mnt/media` or, on Windows, `D:/Media`.
2. `docker compose up -d --build`. The first start downloads Jellyfin (about 500 MB) and the guide (about 300 MB).
3. Open the app and tap **TV** in the top bar. For a minute or two it shows *Setting things up…*. Then Live TV
   fills in over the next few minutes as Jellyfin loads the channel lists.

The TV guide's first download runs in the background and takes a while (roughly 20–40 minutes). After that it
refreshes nightly at 4:00. Tap **TV Settings → Reload channels & guide** to make Jellyfin pick it up right away.

### Media folder permissions (Linux)

The app saves downloaded movies into `FO_MEDIA_DIR/Movies` as user id 1654 (the .NET container user). On Linux,
give it write access once:

```bash
mkdir -p media/Movies media/Shows media/Music
sudo chown -R 1654 media
```

Docker Desktop (Windows/macOS) needs nothing.

## Using it

| Menu (TV app) | What's there |
| --- | --- |
| **Home** | Continue watching, live TV now, next episodes, new movies and shows |
| **Live TV** | Every channel with what's on now; search by channel or show name |
| **Movies** / **Shows** | Your libraries, with search and sorting |
| **Free Classics** | Browse and search the Internet Archive's films. Parents add them to Movies; downloads show progress |
| **TV Settings** | Server status, who can watch what (parents), channel lists (admins), privacy check |

While a video plays, the kitchen screen's screensaver and auto-logout wait.

## Your own movies and shows

Copy files into the media folder, one folder per movie and one per show:

```
media/
  Movies/
    The General (1926)/The General (1926).mp4
  Shows/
    Some Show (2019)/Season 01/Some Show S01E01.mkv
  Music/
    Artist/Album/01 Song.flac
```

Then tap **TV Settings → Look for new files** (Jellyfin also notices new files on its own). See Jellyfin's naming
guides for [movies](https://jellyfin.org/docs/general/server/media/movies) and
[shows](https://jellyfin.org/docs/general/server/media/shows). Discs you own can be ripped with
[MakeMKV](https://www.makemkv.com/) or [HandBrake](https://handbrake.fr/).

MP4 files with H.264 video play straight from the file. Anything else (MKV, HEVC, surround audio…) is converted on
the fly, which uses the server's CPU. A Raspberry Pi struggles with that, a recent mini PC is fine. For heavy use,
see Jellyfin's [hardware acceleration guide](https://jellyfin.org/docs/general/post-install/transcoding/hardware-acceleration/)
(add the GPU device to the `jellyfin` service).

The **Music** library is already created, ready for the upcoming Music app.

## Free classics

The Free Classics page searches the Internet Archive's [feature films](https://archive.org/details/feature_films)
collection: films whose copyright has expired or that their owners released freely. Each film's page shows its
license when the Archive lists one. Uploads aren't checked by the Archive, so if a title surprises you (a recent
film, a big-studio release), open *View on the Internet Archive* and check before adding it.

Downloads are saved as `Movies/<Title> (<Year>)/<Title> (<Year>).mp4`, one at a time. Typical size: 300 MB – 1.5 GB per film.
Removing a film from the downloads list doesn't delete the file; delete it from the media folder.

## Kids and limits

**TV Settings → Who can watch what** (parents):

- **Highest rating**: movies and shows rated above it are hidden (G / TV-Y … R / TV-MA, US ratings). Items without
  a rating, which includes many public-domain films, stay visible.
- **Live TV**: on or off. Channels aren't rated, so it's all or nothing.

Defaults: parents have no limits; kids get *PG / TV-PG* with live TV **off**; the shared Family profile gets
*PG / TV-PG* with live TV **on**.

## Free channel lists

**TV Settings → Free channel lists** (administrators). The app starts with the US list
(`https://iptv-org.github.io/iptv/countries/us.m3u`, about 1,400 channels). Buttons add more:

- English-language channels from every country
- Kids, News, Movies, Documentary and Classic categories

Any M3U playlist address works too. See the full set on [iptv-org's list](https://github.com/iptv-org/iptv/blob/master/PLAYLISTS.md).
Streams come and go: a channel that won't play is usually offline, or only works in its home country.

The **TV guide** covers the Pluto TV and Xumo channels (about 330 of the US list). Other channels show as "Live"
without program names. To guide other services, set `EPG_SITES` on the `epg-init` service to other
[iptv-org/epg sites](https://github.com/iptv-org/epg/blob/master/SITES.md).

## VPN

Even without a VPN, channel providers and the Internet Archive only ever see your **server's** internet address,
never which device or person is watching. Your internet provider can see that the server talks to stream hosts.
A VPN hides both: providers see the VPN's address, and your provider only sees encrypted VPN traffic.

The VPN runs in a [Gluetun](https://github.com/qdm12/gluetun) container. Jellyfin and the guide grabber run inside
its network, and the app's downloads use its proxy. If the VPN connection drops, Gluetun's firewall blocks their
traffic instead of letting it go out unprotected. The rest of the hub (calendar sync, weather, Tailscale) is not
affected.

**You need a WireGuard VPN account.** [Mullvad](https://mullvad.net/) is a good fit: no email or personal
details, a flat price, and it works well with Gluetun. Other providers Gluetun supports also work, see the
[Gluetun wiki](https://github.com/qdm12/gluetun-wiki/tree/main/setup/providers).

### Set it up (Mullvad)

1. Buy time at [mullvad.net](https://mullvad.net/). You get an account number; that's all.
2. In your Mullvad account, open **WireGuard configuration**, generate a key, pick any server, and download the
   configuration file. Open it in a text editor: you need `PrivateKey` and the IPv4 part of `Address`.
3. In `.env`:
   ```env
   COMPOSE_FILE=docker-compose.yml:docker-compose.vpn.yml
   VPN_SERVICE_PROVIDER=mullvad
   WIREGUARD_PRIVATE_KEY=<PrivateKey from the file>
   WIREGUARD_ADDRESSES=<Address, e.g. 10.64.12.34/32>
   VPN_SERVER_COUNTRIES=USA
   ```
   On **Windows**, separate the files with `;` instead of `:`
   (`COMPOSE_FILE=docker-compose.yml;docker-compose.vpn.yml`).
4. `docker compose up -d`, then open **TV Settings → Check what providers see**. It shows the address the
   Watch traffic leaves from and a *Mullvad VPN* badge when it goes through Mullvad.

Streaming from a VPN server far away can be slower; pick a country (or city) near you. Some free channels block
VPN addresses. If one stops working with the VPN on, that's usually why.

## Troubleshooting

| What you see | What to do |
| --- | --- |
| *The TV server isn't running* | Check `COMPOSE_PROFILES` includes `watch`, then `docker compose up -d` and `docker compose logs jellyfin`. |
| *Needs a reset* | Jellyfin was set up outside the app, or the app's database was restored without Jellyfin's data. Run `docker compose rm -sf jellyfin && docker volume rm family-organizer_jellyfin-config family-organizer_jellyfin-cache && docker compose up -d`. The app sets Jellyfin up again (watch history is lost; media files stay). |
| Live TV is empty | Wait a few minutes after setup, or tap *Reload channels & guide*. Check the channel lists in TV Settings. |
| A channel won't play | It's offline, region-locked, or blocks VPNs. Try another. |
| Downloads fail with a permission error | See *Media folder permissions* above. |
| Video stutters | The server is converting a file it can't keep up with. Use MP4/H.264 files, or set up hardware acceleration. |
| With the VPN on, nothing loads | `docker compose logs gluetun`: usually a wrong key or address. Gluetun blocks all Watch traffic until the VPN connects. |

## Turning it off

Remove `watch` from `COMPOSE_PROFILES` (and the VPN `COMPOSE_FILE` line), then
`docker compose up -d --remove-orphans`. The TV app then says its server isn't running. To delete its data too:
`docker volume rm family-organizer_jellyfin-config family-organizer_jellyfin-cache family-organizer_epg-data`.
Your media folder is never deleted.
