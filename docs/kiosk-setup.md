# Kitchen display (kiosk) setup

The app is designed for a 21.5" landscape touchscreen (1920×1080) in the kitchen, but any touchscreen works. You
need a small computer driving the screen that opens the app full-screen at startup. That computer can be the
server itself or a separate device.

## 1. Hardware

- **Screen**: a USB touchscreen monitor (HDMI for video + USB for touch). 21–24" at 1920×1080 is ideal.
- **Computer**: a Raspberry Pi 4/5 (4 GB+), a fanless mini PC, or the server itself if it sits in the kitchen.
- Mount the screen at a comfortable height and make sure the computer has a reliable network connection
  (Ethernet if possible).

## 2. Trust the certificate

The kiosk browser must trust the household certificate, otherwise it shows a warning (and a kiosk browser has no
way to click past it). Either:

- **Option A — HTTPS (separate kiosk computer)**: install `http://<server>/ca.crt` in the kiosk browser. Chromium on
  Linux uses its own certificate database:

  ```bash
  sudo apt install libnss3-tools
  curl -o ~/family-organizer-ca.crt http://<server>/ca.crt
  certutil -d sql:$HOME/.pki/nssdb -A -t "C,," -n family-organizer -i ~/family-organizer-ca.crt
  ```

  On Windows, install it into *Trusted Root Certification Authorities* (see [installation.md](installation.md)).

- **Option B — plain HTTP on the server itself**: if the kiosk browser runs on the same machine as Docker,
  uncomment the `ports: - "127.0.0.1:8080:8080"` lines under `app` in `docker-compose.yml`, run
  `docker compose up -d`, and use `http://localhost:8080`. Browsers treat `localhost` as secure, so no certificate
  is needed. (The port is bound to 127.0.0.1 only, so other devices can't use it.)

## 3. Raspberry Pi OS (Bookworm or later)

1. Install **Raspberry Pi OS with desktop** (64-bit) with Raspberry Pi Imager. Set the hostname, Wi-Fi and a user
   in the imager's settings.
2. Disable screen blanking: `sudo raspi-config` → *Display Options* → *Screen Blanking* → **No**. (The app has its
   own screensaver and night mode.)
3. Optional on-screen keyboard for typing event titles and shopping items: `sudo raspi-config` → *Display
   Options* → *On-screen Keyboard* → enabled always / when no keyboard is connected. (PINs use the app's own
   keypad.)
4. Start Chromium in kiosk mode at login. Recent Raspberry Pi OS uses the **labwc** Wayland compositor; add this to
   `~/.config/labwc/autostart` (create the file if needed):

   ```bash
   chromium --kiosk --noerrdialogs --disable-infobars --no-first-run \
     --disable-session-crashed-bubble --overscroll-history-navigation=0 \
     --disable-pinch --check-for-update-interval=31536000 \
     https://familyhub.local &
   ```

   On older releases the browser binary is called `chromium-browser`, and on X11 (LXDE) the autostart file is
   `~/.config/lxsession/LXDE-pi/autostart` (prefix the command with `@` and drop the `&`).

5. Make sure the Pi logs in automatically to the desktop: `sudo raspi-config` → *System Options* → *Boot / Auto
   Login* → **Desktop Autologin**.
6. Reboot. The app opens full-screen.

To exit kiosk mode for maintenance, plug in a keyboard and press `Alt+F4`, or connect over SSH.

## 4. Mini PC with Ubuntu / Debian

Use the same Chromium flags. With GNOME, create `~/.config/autostart/family-organizer.desktop`:

```ini
[Desktop Entry]
Type=Application
Name=Family Organizer
Exec=chromium --kiosk --noerrdialogs --disable-infobars --no-first-run --disable-session-crashed-bubble --overscroll-history-navigation=0 --disable-pinch https://familyhub.local
X-GNOME-Autostart-enabled=true
```

Turn off screen blanking and automatic suspend in Settings → Power, enable automatic login in Settings → Users,
and enable the on-screen keyboard in Settings → Accessibility if you want one.

## 5. Windows

- Microsoft Edge kiosk mode: create a shortcut in `shell:startup` with target

  ```
  "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --kiosk https://familyhub.local --edge-kiosk-type=fullscreen --no-first-run
  ```

- Or use Windows' **Assigned Access** (Settings → Accounts → Other users → *Set up a kiosk*) with Edge.
- Set Power & battery → Screen and sleep to **Never**. Windows' touch keyboard appears automatically in text
  fields.

## 6. Register the screen as a family display

With the browser open on the kiosk:

1. Tap **Log in** → *Administrator login* and sign in with the admin username + password.
2. Menu → **Settings** → *This device* → **Make family display**.
3. Log out.

The kiosk now always shows the family dashboard. Anyone can tap **Log in** + PIN to act as themselves; they're
logged out automatically after the *Display auto-logout* time. After the *Screensaver* time without touches the
photo slideshow starts; touching the screen returns to the dashboard.

## 7. Night time

- **Night mode** (Settings → *Dim family displays at night*) dims the screen and shows a dark clock between the
  times you choose. Touches still work.
- To switch the monitor off completely overnight, schedule it on the kiosk computer, e.g. on Raspberry Pi OS
  (Wayland) with `crontab -e`:

  ```cron
  0 22 * * * WAYLAND_DISPLAY=wayland-0 XDG_RUNTIME_DIR=/run/user/1000 wlr-randr --output HDMI-A-1 --off
  0 6  * * * WAYLAND_DISPLAY=wayland-0 XDG_RUNTIME_DIR=/run/user/1000 wlr-randr --output HDMI-A-1 --on
  ```

  (Check the output name with `wlr-randr`.)

## Tips

- Set the browser zoom (Ctrl + / Ctrl −) if text looks too small or large; Chromium remembers it per site.
- If the screen shows an old version after an upgrade, the app updates itself on the next reload; rebooting the
  kiosk also works.
- If the kiosk shows the login screen instead of the family dashboard, its browser data was cleared — register it
  as a family display again.
