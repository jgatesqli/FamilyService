# Music app

**Music** is the hub's third app, next to **Planner** and **TV** (tabs in the top bar). It plays:

- **Your own music.** Albums, artists and songs from the `Music` folder in your media folder.
- **Internet radio.** About 50,000 stations from [radio-browser.info](https://www.radio-browser.info), a free,
  community-run directory. Browse by genre, country or name and save family favorites.
- **Free music from the [Internet Archive](https://archive.org/details/audio).** Listen straight away, and parents
  can add albums to your library:
  - **Live concerts**: the Live Music Archive, about 300,000 recordings by bands that welcome fans taping
    their shows (the Grateful Dead, Phish, moe., and thousands of others).
  - **Netlabel albums**: tens of thousands of albums independent labels give away under Creative Commons
    licenses.

A **player bar** stays at the bottom of every page, in Planner and TV too, so music keeps playing while you use the
rest of the hub. Tap it for **Now Playing**, with the queue, shuffle and repeat. Phones show the usual lock-screen
controls. On the kitchen screen, music keeps playing under the screensaver, which shows what's on. Starting a TV
video pauses the music.

## Turning it on

Music uses the same media server as TV, so if TV is on, Music is too. If not, see [Watch / TV: Turn it on](watch.md#turn-it-on)
(`COMPOSE_PROFILES=watch`). **Radio and free music work even while the media server is down**; only your own library
needs it.

## Your own music

Copy music into the media folder's `Music` folder, one folder per artist and one per album:

```
media/
  Music/
    Artist Name/
      Album Name (1999)/
        01 First Song.mp3
        02 Second Song.flac
```

The media server reads titles, track numbers and album art from the files' tags, so well-tagged files matter more
than folder names. [MusicBrainz Picard](https://picard.musicbrainz.org/) fixes tags for free. Then tap
**Music Settings → Look for new files** (it also notices new files on its own, except on Docker Desktop for Windows).

MP3, AAC/M4A, FLAC, Ogg and Opus play directly. Anything else is converted to MP3 on the fly.

## Internet radio

- **Family favorites** (the star) are shared by everyone and need someone logged in to change.
- **Streams go through the home server**, not straight from the device. Stations see the server's address (or
  the VPN's, if it's on), never which phone or person is listening. This also lets `http://`-only stations play in
  the app.
- The server refuses station addresses that point into your home or Docker network.
- Stations aren't rated, so radio is on or off per person in **Music Settings** (parents). Defaults: on for
  parents and the shared Family profile, off for kids.
- Some stations stop working now and then. The list hides stations radio-browser.info's checks found broken, but
  try another if one won't play.

## Free music (Internet Archive)

- Tap a concert or album to see its tracks. **Play** streams it straight from the Archive through the server, with
  nothing saved. Parents can **Add to library**, which downloads the MP3s into
  `Music/<Artist>/<Album> (<Year>)/` with progress shown, so they then appear in your library like your own music.
- Some bands allow listening but not downloading (most famously the Grateful Dead's soundboard recordings). Those
  can only be played; the app hides *Add to library* for them.
- Netlabel albums show their Creative Commons license (follow it if you share them). The netlabel list leaves out
  items tagged as adult.

## Limits and settings

| Setting | Where |
| --- | --- |
| Radio on/off per person | **Music Settings** (parents) |
| Highest rating per person (applies to rated music too) | **TV Settings** (parents) |
| Look for new music files | **Music Settings** |

## Privacy

- The same as TV: no accounts, nothing tracked. Your library, history and favorites stay on your server.
- Radio streams and logos, Archive streams and downloads, and directory lookups all go out from the server, and
  through the VPN when it's on.
- When a station starts, the app tells radio-browser.info (from the server), as its own apps do. That's how the
  directory ranks popular stations.
