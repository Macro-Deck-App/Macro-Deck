---
title: Troubleshooting
description: Fixes for common problems when installing, connecting and using Macro Deck.
---

Find your symptom below. If nothing here helps, ask on [Discord](https://discord.macro-deck.app) or
[open an issue on GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues) and attach your logs.
A problem with a plugin, icon pack or theme from the Store belongs to its creator: use the links on the item's Store
page to open an issue in its repository or report it.

## Where to find the logs

Macro Deck writes its logs to the `logs` folder inside its data folder:

| System | Data folder |
| --- | --- |
| Windows | `%APPDATA%\MacroDeck` |
| macOS | `~/Library/Application Support/MacroDeck` |
| Linux | `~/.local/share/MacroDeck`, or `$XDG_DATA_HOME/MacroDeck` if that is set |
| [Portable mode](/guide/installation/#portable-mode-windows) | The `Data` folder next to `MacroDeck.exe` |

## An exported profile, folder or button will not import

An invalid JSON error identifies a location such as
`content.json:$.widgets[0].width:2:24`: the archive entry, the JSON path, then the line and byte position
(both start at one). The byte position may differ from a text editor's character column when the line
contains non-ASCII text.

If you generated or edited the archive yourself, check that field's type and the JSON syntax. For example,
grid dimensions require integer tokens such as `3`, not `3.0`. Re-exporting the item from Macro Deck is
another way to obtain the supported format. A valid JSON file can still contain an incompatible field type.

If the file came from someone else, share the error location with its creator. Do not post an entire
archive publicly if it contains private commands, variables or secrets. Other archive failures can still
show the general invalid-archive error; the JSON location is only available when parsing fails.

JSON rejections during profile, folder or button import, and invalid JSON found while inspecting a
manifest, also produce a warning in the existing host logs. Look for `Rejected portable archive`:
the entry records the operation, `InvalidJson` and the same JSON location shown in the dialog. The log
does not include the archive contents, password or local filename. The configured minimum log level
must allow warnings. JSON paths can include custom field names, so review an excerpt before sharing it.

## Check the network in Macro Deck

**Settings > Network** has a **Connection check**. It looks at the most common causes on the computer running
Macro Deck and marks each one as passed, as a warning or as a problem:

- whether Macro Deck is listening on its port, and on which one,
- which network addresses the computer has and which of them are in the QR code,
- whether a firewall on the computer lets devices reach Macro Deck.

**Learn more** next to a result opens the matching section below. Choose **Check again** after you changed
something. The check cannot see your router or the other device, so when everything passes and a device still
cannot connect, go through [a device cannot connect](#a-device-cannot-connect).

## A device cannot connect

- **Same network:** your phone, tablet or browser must be on the same network as the computer
  running Macro Deck. A phone on mobile data cannot reach it.
- **Client isolation:** many routers can stop devices on the same Wi-Fi from reaching each other,
  often called AP isolation, client isolation or wireless isolation. Guest networks and public
  Wi-Fi almost always have it on. Connect both devices to the main network, or turn the setting
  off in your router.
- **Different subnets:** a mesh system, a second router or separate networks for 2.4 GHz and 5 GHz
  can put the two devices in different subnets that do not route to each other. Compare the first
  parts of both devices' IP addresses, for example `192.168.1.x` and `192.168.0.x`.
- **VPN:** a VPN on either device can send local traffic through the tunnel instead of your
  network. Disconnect it, or allow local network access in the VPN app.
- **Local network permission:** on iPhone and iPad, apps and some browsers such as Chrome need the
  Local Network permission, under **Settings > Privacy & Security > Local Network**.
- **Port:** Macro Deck listens on port `8193` by default, and on `8194` for HTTPS. You can see the
  port it is actually using in **Settings > Network**.
- **Firewall:** allow Macro Deck, or the port above, through the firewall of the computer running it.
  The [connection check](#check-the-network-in-macro-deck) shows whether the firewall lets devices in.
- **Wi-Fi driver:** see [the connection drops after a few minutes](#the-connection-drops-after-a-few-minutes).
- **No Wi-Fi at all:** a phone or tablet can connect over a USB cable instead, see
  [Connect over USB](/guide/usb-connection/).

## The connection drops after a few minutes

Devices connect at first, then disconnect or stop responding after a few minutes, often while the
deck sits idle.

- **Wi-Fi driver of the computer:** some Wi-Fi adapter drivers, especially in laptops, drop clients
  that have been idle for a few minutes. Update the driver from the laptop or adapter manufacturer.
  Do not fall back to a much older driver instead: it can make the adapter unstable on newer
  hardware.
- **Power saving:** in Windows, open **Device Manager**, open the Wi-Fi adapter's properties and turn
  off **Allow the computer to turn off this device to save power** on **Power Management**.
- **Wired connection:** connect the computer running Macro Deck to the router with a cable. A phone
  or tablet can also [connect over USB](/guide/usb-connection/).

## Macro Deck is not listening on its port

If another program already uses the port, Macro Deck starts without it and devices cannot connect.
**Settings > Network** then says the port could not be used. Choose a different port there and
restart Macro Deck.

## Some addresses are not in the QR code

The QR code and the address list for devices only contain addresses of the computer's local network
adapters. Addresses of adapters a phone usually cannot reach are left out: virtual adapters of Hyper-V, WSL,
VirtualBox or VMware, container networks such as Docker, VPN adapters such as Tailscale, ZeroTier or
WireGuard, and self-assigned addresses that start with `169.254`. The connection check lists every address
with its adapter, and whether it is in the QR code.

If the computer has no local network address at all, the QR code contains the other addresses anyway, and
the check shows a warning. A self-assigned `169.254` address usually means the computer did not get an
address from the router: check the cable or the Wi-Fi connection.

If Hyper-V shares the network adapter with a virtual switch of type **External**, Windows moves the
computer's own address to a `vEthernet` adapter. Macro Deck then takes it for a virtual adapter. If a device
cannot connect because of that, type the address yourself, see [enter the address](/guide/companion-app/setup/#enter-the-address).

## Windows Firewall blocks Macro Deck

The installer creates a Windows Firewall rule that lets devices reach Macro Deck. There is none if you
declined the administrator prompt during the installation or use the portable version. If you chose
**Cancel** when Windows asked whether to allow Macro Deck, Windows created a rule that blocks it, and a
blocking rule wins over an allowing one.

When the connection check finds no allowing rule, or a blocking one, choose **Fix firewall rule** in
**Settings > Network** and confirm the Windows prompt. Macro Deck then replaces its incoming firewall rules,
blocking ones included, with one that allows it on every network. The prompt names **Windows Command
Processor**, which runs the firewall command.

To do it yourself, open **Windows Defender Firewall with Advanced Security**, delete the blocking rules for
Macro Deck under **Inbound Rules** and create an allowing rule for the program. A rule you create by hand often
applies to **Private** networks only. The check shows the network profile of each address: if Windows
treats your network as **Public**, either set the network to **Private** in **Settings > Network & internet**
or let the rule apply to public networks too.

If your organization manages the firewall, its rules replace yours, and only an administrator can allow
Macro Deck.

## Another program manages the firewall

When a security program such as an antivirus suite replaces Windows Firewall, Macro Deck cannot read its
rules. Open that program and allow Macro Deck there, or the port shown in **Settings > Network**.

## The macOS firewall blocks Macro Deck

macOS asks whether to allow incoming connections the first time a device connects to Macro Deck. If you
chose **Deny**, or if the firewall blocks all incoming connections, devices cannot connect. Open **System
Settings > Network > Firewall > Options**, turn off **Block all incoming connections** and set Macro Deck to
**Allow incoming connections**.

## A Linux firewall blocks Macro Deck

The connection check only says whether ufw or firewalld is active; it does not read their rules. If a device
cannot connect, allow the port shown in **Settings > Network**, for example `8193`:

```bash
sudo ufw allow 8193/tcp
```

```bash
sudo firewall-cmd --permanent --add-port=8193/tcp && sudo firewall-cmd --reload
```

Also allow the HTTPS port if you turned on HTTPS.

## Macro Deck stays on Connecting to Macro Deck

The Macro Deck window shows **Connecting to Macro Deck…** while it reaches the part of Macro Deck that
runs in the background. When that takes longer than about 15 seconds, the window adds
**Macro Deck is taking longer than usual to start.**

1. Quit Macro Deck completely and start it again.
2. If the window stays on that message, open the [logs](#where-to-find-the-logs):
   - `bootstrapper-<date>.log` contains lines starting with
     `[window] the UI cannot reach the host`. Each one names the step that failed and why.
   - `host-<date>.log` contains `Refused a UI WebSocket` when Macro Deck turned the window's
     connection down.
3. Ask for help as described at the top of this page and attach both files.

### On Linux: a locked wallet or keyring

Macro Deck keeps the key that protects your stored secrets in your desktop's password storage, KDE Wallet
or GNOME Keyring. If that storage is locked when Macro Deck starts, your desktop asks for its password.
This is common when you sign in automatically, without typing a password.

- Enter the wallet or keyring password when asked. Macro Deck then restarts by itself and opens normally.
- If you do not answer within about 15 seconds, or you closed that prompt, Macro Deck opens anyway and
  shows **Macro Deck cannot reach your secret storage**. Unlock the wallet in KDE Wallet Manager or
  Passwords and Keys, or enter its password if your desktop asks again, then select **Try again**. Macro
  Deck restarts by itself and opens normally.
- The same message appears when no password storage is running at all, which happens on desktops that do
  not start one for you. Start it, then select **Try again**.
- **Use recovery key instead** helps when the password storage no longer holds Macro Deck's key, for
  example after the wallet was reset. It does not help while the storage stays locked or is not running:
  Macro Deck has to store the key there again, so it brings you back to the same message. If you no
  longer have the key, see [I lost my recovery key](#i-lost-my-recovery-key).

## I lost my recovery key

When Macro Deck cannot open the stored secrets on this computer, it asks for your recovery key on the
**Enter your recovery key** screen. Without that key, the data of this installation cannot be opened
anymore. To use Macro Deck again, start over:

1. Select **Reset Macro Deck** on that screen. If you see **Macro Deck cannot reach your secret storage**
   instead, first try to unlock the storage as described above. Your data is not lost in that case. To
   reset anyway, select **Use recovery key instead** first.
2. Read the warning and confirm with **Reset Macro Deck**.
3. Macro Deck restarts and opens the first setup. If it cannot restart itself, it asks you to do it. Until
   then nothing is deleted, and **Cancel reset** keeps your data.

The reset permanently deletes your profiles, settings, plugins and stored secrets on this computer, and
the key that Macro Deck kept in the system's password storage. It cannot be undone. Set up your phones,
tablets and other devices again afterwards. A device that trusted Macro Deck's certificate has to trust the
new one.

Your backups and the [logs](#where-to-find-the-logs) are kept. The backups are listed as **Needs recovery
key**: you can restore one if you find the recovery key it was made with.

If Macro Deck says that it could not be reset, your data was not changed. Close other programs that use
Macro Deck's data folder and try again.

## A device says the deck needs an update

After Macro Deck is updated, connected devices load the new version of the deck by themselves. If a device
keeps the old version, it shows **This deck needs an update** instead of the deck.

- Select **Update now**. The device drops the copy of the deck it kept and loads the current one.
- If the screen comes back, clear the website data for Macro Deck's address in the browser settings. If you
  added the deck to your home screen, remove it and add it again.

The desktop app shows **Macro Deck needs to refresh** for the same situation. Select **Refresh**, or quit
Macro Deck completely and open it again.

## Macro Deck was not updated completely

Macro Deck shows **Macro Deck was not updated completely** when some of its files are missing or do not
match the version that is installed. This happens when an update was interrupted, for example when
antivirus software held back some of Macro Deck's files while they were being installed. Devices and the
desktop app show it when the files for the interface are affected, and the desktop app also shows it as a
notification when Macro Deck checks its own files on startup. Clearing the browser cache does not help here.

1. Download the latest version of Macro Deck and install it again over the existing installation. Your
   decks and settings stay in the [data folder](#where-to-find-the-logs), which the installation does not
   replace.
2. If your antivirus software reported a Macro Deck file during the update, allow that file, then repeat
   the installation.
3. Select **Retry** on the device.

Both screens show the build of the interface and the build of Macro Deck on the computer. Include them
when you ask for help.

If the notification appears in the desktop app, install Macro Deck again the same way: select **Open
download page** in the notification, install the download over the existing installation, and start
Macro Deck again. **Open logs** lists the files that were missing or did not match. If Macro Deck no
longer starts at all, the **Macro Deck stopped** window says the same and links to the download page.

If you installed Macro Deck with a Linux package manager (APT, the DEB or RPM package, or the AUR), install
it again with that package manager instead, for example `sudo apt install --reinstall macro-deck`.

## Buttons do nothing and devices show a lock screen

Macro Deck does not run actions while the computer it runs on is locked. Unlock the computer and try again.
Some Linux computers do not report their lock, see
[Buttons still work while a Linux computer is locked](#buttons-still-work-while-a-linux-computer-is-locked).

Connected devices show a lock screen for as long as the computer is locked. You can keep the deck
visible instead by turning off **Lock clients when this computer is locked** in
**Settings > Security**. Actions stay blocked either way, and so do widgets and dialogs that come from a
plugin or an integration, such as the Twitch and YouTube chat: pressing one shows that the computer is
locked, and the widget keeps showing its content.

## Buttons still work while a Linux computer is locked

On Linux, Macro Deck knows that the computer is locked only when the desktop reports the lock to systemd-logind.
GNOME and KDE Plasma do. Macro Deck cannot see the lock in these cases:

- A lock screen that does not report to systemd-logind, such as many standalone lockers for window managers.
- A system without systemd-logind.
- Macro Deck started before you logged in to the desktop. Restart Macro Deck after logging in.

Locking the computer then changes nothing for Macro Deck. Connected devices keep showing the deck, and anyone using one of them or a hardware deck can still press
buttons, run scripts and use widgets. Their actions run on the locked computer as if it were unlocked, for
example opening websites, starting programs or running commands. **Lock clients when this computer is
locked** in **Settings > Security** has no effect there, and the **System** integration's **Locked** variable
(`system_locked`) stays `false` or has no value.

If nobody else should be able to use the computer through Macro Deck while you are away, quit Macro Deck
before you leave it.

## A dialog says it cannot be shown

Some buttons ask a question first, for example a countdown that asks for its duration. If that dialog
could not be opened, or was closed before it showed anything, it says **This dialog cannot be shown**
and an error code instead. Close it and press the button again; the action that asked is cancelled,
not left waiting.

If it keeps happening, report it with the error code and your [logs](#where-to-find-the-logs). The log
records which dialog was refused and why.

## The visual editor says a configuration is too large

A widget's editor shows its settings in **Visual** mode for as long as the configuration fits. A button
with a very large number of actions across its triggers and events can outgrow it. The editor then says
the configuration is too large instead of showing the settings, and **Save** stays off in **Visual**
mode.

- If an edit you just made caused it, choose **Restore last working version**. The editor goes back to
  the last configuration it could show, and you can continue there.
- If the configuration was already that large when you opened it, switch to **JSON** mode and remove
  some actions or events.

To keep a button small, put a long list of actions into a [script](/guide/automations/)
and run it from the button with **Run Script**.

## The Companion app stays unlicensed after a purchase

When a Companion app that was bought connects, Macro Deck exchanges the purchase for a license with the
Macro Deck servers. **Settings > Companion App** shows the progress:

- **Your purchase is being turned into a license:** the computer running Macro Deck needs an internet
  connection. Macro Deck keeps trying on its own, first after a few seconds and then less often, at
  least every 30 minutes, also after a restart. The page shows when the next attempt runs. A purchase
  the store is still processing can take a while.
- **Licensed:** Macro Deck hands the license to every Companion app that connects to it.
- **Licenses cannot be checked right now:** Windows' cryptography service is not available, so Macro Deck
  cannot check any license. It keeps the license it has and checks again on its own. Make sure the
  **CNG Key Isolation** service (KeyIso) is running in **Services**, or restart the computer.
- **Not licensed, nothing pending:** the store did not confirm the purchase, for example after a
  refund or for a test purchase. Macro Deck asks again at most once a day, and never again for a
  refunded, cancelled or revoked purchase. Check the purchase in the Google Play or App Store account
  the app was bought with, and ask on Discord if it looks right there.

If you bought the Macro Deck 2 app for iPhone or iPad, you do not need to buy the Companion app again. Open
the Macro Deck 2 app on the same network, choose **Transfer my purchase** and confirm that the identity it
shows matches **Identity** in Macro Deck's connection panel. Macro Deck then turns the purchase into a license
like any other, and the page above shows its progress. A download from the time the app was still free is
not a purchase and cannot be transferred. If the app reports that the purchase could not be verified, the
Macro Deck servers may not accept these purchases yet; try again a day later.

When you are signed in under **Settings > Account**, Macro Deck saves a license it got from a purchase to
your Macro Deck account, and the page says so. Your other computers signed in to the same account that
have no license yet receive it within about a minute, and hand it to their Companion apps. Macro Deck
shows a notification whenever it receives a license from a device or downloads one from your account. A
license a computer only received from someone else's Companion app is not saved to your account; a
license that was already on the computer before it could save licenses to accounts is treated like one
from a purchase. If a computer already has a different working license, it keeps it; a revoked license is
replaced by the working one.

For support, quote the **License ID** shown on that page. It is safe to share; the license itself is
never shown.

## Macro Deck does not open a second time

Only one Macro Deck can run on a computer at a time. If it is already running, starting it again
does not open a second copy. Look for the running Macro Deck in the system tray or menu bar.

If you quit from the menu bar or system tray while Macro Deck is still restoring a backup or preparing its
data at startup, it finishes that first, for up to 15 minutes. Until then, starting it again shows nothing.

If you start Macro Deck again right after quitting it, it can take up to about a minute to open: it waits
for the previous Macro Deck to finish shutting down. One that does not finish in that time is ended.

If Macro Deck says another host is already running under this account, a host is still running without
its window. Close it or restart the computer, then start Macro Deck again. On Linux and macOS, a host
stops on its own within a few seconds once the Macro Deck that started it has ended, even when Macro Deck
crashed or was killed; a host left over by an older version does not.

To quit Macro Deck from a terminal or a script, start the Macro Deck program with `--quit` as its only
argument. That quits the running Macro Deck the same way **Quit** in the tray menu does, and starts
nothing when Macro Deck is not running. On macOS, run the program inside the app bundle directly: `open`
only brings the running Macro Deck to the front.

On Linux, two users on one computer can each run their own Macro Deck at the same time. The first one
keeps the default public port, so the second one starts without it: its devices connect once you
[choose another port](#macro-deck-is-not-listening-on-its-port).

## Macro Deck shows an older version after you started a new one

**About** and the version at the bottom of the sidebar show the version that is actually running. If they
show an older version than the one you just started, for example after downloading a new AppImage, the
older Macro Deck was still running in the system tray, and plugins that need the newer version cannot be
installed. Current versions close the running Macro Deck and start the new one when you start a different
version. Older versions do not, so:

1. Select **Quit** in the Macro Deck tray menu.
2. Start the new version again.

If you start Macro Deck automatically when you sign in, it starts the new version from then on once the
new version has run.

## Macro Deck stopped

Macro Deck runs its host, the part that talks to your devices and plugins, as a separate process. If
the host stops unexpectedly, Macro Deck restarts it on its own: up to three times, waiting a few
seconds longer before each attempt. Devices reconnect once the host is back, and the log records
every attempt.

If the host does not come back, or does not start at all, Macro Deck shows a **Macro Deck stopped**
window instead:

![The Macro Deck stopped window: the number of restart attempts, the exit code and the host output, with links to GitHub and Discord](../../../assets/guide/host-error-window.png)

- **Copy details** copies the exit code and the last lines of the host output. Include them, along
  with your [logs](#where-to-find-the-logs), when you report the problem.
- **Restart Macro Deck** starts Macro Deck again from scratch.
- **Quit**, or closing the window, quits Macro Deck.

If the window says a port is already in use, see
[Macro Deck is not listening on its port](#macro-deck-is-not-listening-on-its-port).

If the window says Macro Deck could not use the operating system's cryptography service, Windows' **CNG
Key Isolation** service (KeyIso) is stopped or not reachable. Open **Services**, start **CNG Key
Isolation** (and change its startup type if it was set to **Disabled**), or restart the computer.
Then choose **Restart Macro Deck**. While that service is unavailable Macro Deck also cannot serve HTTPS
and cannot check Companion licenses; both come back once the service runs again. A Companion app paired
with this computer shows it as offline until then, without asking you to pair it again, and keeps its
own license or trial.

If the window says this data folder was last used by a newer version of Macro Deck, you started an older
version than the one that used it last, for example after switching back to an older release. Macro Deck stops
before it changes anything, so your data is unchanged: install the newest Macro Deck you used with this data
again.

If the host does not start although nothing seems to use the port, a host left over from an earlier
Macro Deck may still be running and can no longer be taken over. End the **Macro Deck Host** process in
Task Manager or Activity Monitor, then choose **Restart Macro Deck**.

## A plugin keeps Macro Deck from starting or working

Start the Macro Deck program with `--disable-plugins`. Macro Deck then starts without starting any
installed plugin, and the status bar shows **Plugins disabled**. Your plugins stay installed and listed,
and you can uninstall one without starting it.

To find the plugin that causes the problem, turn on developer mode and open **Developer Tools**. Under
**Managed plugins**, every plugin shows whether it is stopped or running. Start them one at a time: a
started plugin runs as usual, with its logs and errors, and one that fails to start does not affect
Macro Deck.

This only applies until you quit Macro Deck. Starting or stopping a plugin in this mode does not change
which plugins start the next time, and plugins are not updated automatically. A plugin you install in
this mode runs right away but only starts automatically again once you start it in a normal session.
When Macro Deck restarts itself, for example after an update, it stays in this mode.

Quit Macro Deck before you start it with `--disable-plugins`. If it is already running, the program says
so and exits without changing anything. If the running Macro Deck is still starting or shows that it
stopped, the new start only brings its window to the front.

## Keeping a plugin installed without running it

Switch the plugin's integration off under **Integrations**. Macro Deck then stops the plugin and does not
start it again, also not when Macro Deck starts, until you switch the integration back on. Opening the
plugin's setup starts it for as long as the setup is open. Deleting a plugin's last configuration switches
its integration off too.

A plugin whose integration is switched off cannot be started from **Developer Tools**; switch the
integration on instead. A plugin that you have never set up and never switched off keeps running, so that
its setup can open.

## Command-line options

Start the Macro Deck program with one of these options to get information without starting Macro Deck.
They only read the installed files, start no plugin and also work while Macro Deck is running.

| Option | What it does |
| --- | --- |
| `--help`, `-h` | Lists the command-line options. |
| `--version` | Shows the installed version and build. |
| `--list-plugins` | Lists every installed plugin with its name, identifier and versions. A plugin whose files are damaged is listed with what is wrong, and the others are still listed. |
| `--disable-plugins` | Starts Macro Deck without starting installed plugins, see [above](#a-plugin-keeps-macro-deck-from-starting-or-working). |
| `--quit` | Quits the running Macro Deck, see [Macro Deck does not open a second time](#macro-deck-does-not-open-a-second-time). |

The output is in the language of your operating system. The exit code is `0` when the command worked,
`1` when the plugins folder or the Macro Deck installation could not be read, and `89` when
`--disable-plugins` found Macro Deck already running.

On Windows, a Command Prompt or PowerShell window does not wait for Macro Deck, so the output appears
after the next prompt and the exit code is lost. Run it from a batch file, which waits, or in PowerShell use
`(Start-Process "Macro Deck.exe" --version -Wait -PassThru -NoNewWindow).ExitCode` for the exit code or
`& "Macro Deck.exe" --version | Out-String` for the output. On macOS, run the program inside the app
bundle directly, not with `open`.

## Plugins show up as dotnet in Task Manager

Most plugins run on the .NET runtime that comes with Macro Deck, so Task Manager and Activity Monitor
list them as `dotnet` or ".NET Host" rather than by the plugin's name. This is expected; ending
Macro Deck ends them too. **Settings > About** lists the .NET runtimes that come with Macro Deck under
**Bundled .NET runtimes**.

## A plugin in the Store shows Certificate revoked

Macro Deck revoked the certificate that signed the installed version of this plugin, or the certificate
that vouches for it. The installed version keeps working, but Macro Deck refuses to install or update
anything signed with that certificate. Wait for an update signed with a new certificate, or uninstall the
plugin if you no longer trust it. Installing or updating it from the Store fails with the message that
Macro Deck could not verify who published the package.

## A plugin update says it is signed by a different publisher

The package or Store update was signed by someone other than the publisher of the version you already have,
so Macro Deck kept your installed version. A package that claims to be an update of a plugin but comes from
another publisher could take over everything that plugin stores, such as its accounts and settings. Get
updates from the plugin's own publisher. If the plugin really changed hands, or you want to switch to the
other publisher's package, uninstall the plugin first and tick **Also delete the plugin's stored data**,
then install it again.

## Keyboard actions do nothing in an app started as administrator

Windows does not let an app pass keys or text to an app that runs with higher privileges. If Macro Deck runs
normally and the app you type into was started as administrator, keyboard actions do nothing there, in every
target mode. Macro Deck writes a warning naming the app to its log. Start both the same way: run Macro Deck as
administrator too, or start the other app without administrator rights.

## Keyboard actions or Automatic activation do not reach an app on Wayland

Most Linux desktops use Wayland by default. Macro Deck works through X11 there, using XWayland, so it only sees
apps that run through XWayland:

- **Keyboard:** apps running natively on Wayland may not receive keys or text, and keyboard actions that target
  an app cannot find them.
- **Automatic activation:** a folder does not open when a native Wayland app gets focus.
- **Focused app variables:** they keep their last value while a native Wayland app has focus.
- **Mouse:** moving to a fixed position may land somewhere else or do nothing.

The **Keyboard** and **System** integrations show a warning for this, and so does the Automatic activation dialog.
To avoid these limits, log in to an X11 session if your desktop offers one, or run the app through XWayland.

## Keyboard and mouse stop working after the X server restarts

On Linux, Macro Deck keeps running when the X server it uses goes away, for example when the display server
restarts or you log out without quitting Macro Deck. While no X server is reachable, keyboard and mouse actions
fail, and the **Keyboard** and **Mouse** integrations show that simulation is unavailable. Once an X server is
back on the same display, they work again within a few seconds, without restarting Macro Deck.

Two cases still close Macro Deck:

- distributions with libX11 older than 1.7, such as Red Hat Enterprise Linux 8 and its rebuilds;
- rarely, an X server that goes away at the very moment Macro Deck is typing text.

Start Macro Deck again in that case.

## A reverse proxy or firewall blocks a connection to a service

Some reverse proxies and anti-bot protections reject requests they take for automated traffic, so an
integration such as Home Assistant behind a proxy cannot connect. Macro Deck identifies itself to the
services its built-in integrations talk to with a `User-Agent` of `MacroDeck/` followed by the running
version. If your proxy blocks it, open **Settings > Advanced > HTTP** and enter a value the proxy accepts
under **HTTP User-Agent**. **Restore default** puts the standard value back.

- A change applies to new requests and new connections. A connection that is already open, such as a
  Home Assistant WebSocket, keeps the old value until it reconnects.
- The setting covers the built-in integrations only. Plugins from the Store set their own `User-Agent`.
- The integrations for OBS Studio and the Twitch API do not send this header, so the setting has no effect
  on them.

## A Home Assistant Event trigger never fires

Home Assistant sends every event only to a user who is an administrator. If the token Macro Deck uses
belongs to a user without administrator rights, the integration still connects: entities, actions and
variables work, and the integration shows a notice that its events are limited. Home Assistant then sends
only state changes and a few system events, so a **Home Assistant Event** trigger for an automation, a
script, a button press or a custom event never fires. An **Entity State Changed** trigger is not affected.

To receive every event, open **Settings > People** in Home Assistant, select the user and turn on
**Administrator**. Macro Deck picks the change up the next time it connects to Home Assistant, for
example after a restart.

## Discord cannot be connected

If the Discord setup says that only a Discord Rich Presence service was found, or Discord stays
disconnected, Macro Deck cannot find the official Discord desktop app. Third-party clients such as
Vesktop, Equibop, Legcord or Dorion can share game activity, but Macro Deck cannot control them.
Start the official Discord desktop app, including the Flatpak or Snap version on Linux, and try
again. The third-party client can keep running alongside it.

If Discord is running but refuses the connection, Macro Deck checks which program holds Discord's
connection and names the cause in the setup and under **Integrations**:

- **Different privileges:** one of Macro Deck and Discord was started as administrator. Start both
  the same way.
- **Another Windows user or session:** Discord runs under a different account or in another
  session, for example through fast user switching. Start Discord under the same user as Macro Deck.
- **Another program occupies Discord's connection:** the message names the program. Close it and
  restart Discord.
- **Blocked although both run with the same privileges:** security software is the likely cause.
  Allow Macro Deck in it.
- **Macro Deck could not find out why:** check all of the above. The [logs](#where-to-find-the-logs)
  contain a warning with the program, session and privileges Macro Deck found.

If the setup says that **Discord refused the permissions Macro Deck needs**, Discord does not let your
account use the application you entered. Create the application in the Discord Developer Portal with
the same account that is signed in to the Discord desktop app. If you use Discord's account switcher,
check which account is active. An application owned by a team works only for members of that team.

## Spotify sign-in says Spotify could not be reached

After you log in to Spotify, the setup says **Spotify could not be reached or did not respond in time**.
Macro Deck could not finish the sign-in with Spotify, usually because the internet connection dropped or a
firewall, proxy or VPN blocks `accounts.spotify.com`. Check the connection and choose **Continue**: Macro Deck
opens the Spotify login again and finishes the sign-in with it. If a proxy blocks the request, see
[A reverse proxy or firewall blocks a connection to a service](#a-reverse-proxy-or-firewall-blocks-a-connection-to-a-service).

## Google Calendar asks you to sign in again

**Integrations** shows **Google sign-in expired** for an account, and calendar widgets say **Some
calendars couldn't be updated** while they keep showing that account's last known events.

- **Every 7 days:** the OAuth consent screen of your Google Cloud client is still in **Testing**, and
  Google ends every sign-in after 7 days. In the Google Cloud Console, set its publishing status to **In
  production**, then sign in again as below. After that, Google no longer ends the sign-in after 7 days.
- **Sign in again** with **Edit connection** or **Reconfigure** next to the account on the Google Calendar
  page. That keeps the account, so widgets and triggers set to its calendars keep working. If you add it
  with **Add configuration** instead, **Integrations** then shows **Google account connected twice**:
  remove the older configuration, and pick the account's calendars again where you had chosen them.
- **Access removed:** if you removed Macro Deck's access in your Google account, or deleted the OAuth
  client in Google Cloud, sign in again, with a new client if needed.
- **Google did not grant lasting access** while connecting: remove the app's access in your Google
  account, then connect again.

## Outlook Calendar asks you to sign in again

**Integrations** shows **Microsoft sign-in expired** for an account, and calendar widgets say **Some
calendars couldn't be updated** while they keep showing that account's last known events.

- **Sign in again** with **Edit connection** or **Reconfigure** next to the account on the Outlook Calendar
  page, and confirm its calendars. That keeps the account, so widgets and triggers set to its calendars keep
  working. If you add it with **Add configuration** instead, **Integrations** then shows **Microsoft account
  connected twice**: remove the older configuration.
- **Access removed:** if you removed the app's access in your Microsoft account, your organization revoked it,
  or the app registration of your own app was deleted or its permissions changed, sign in again.

## Some calendars of an Outlook account can't be read

**Integrations** shows **Some calendars of** your account **can't be read**: Microsoft no longer returns a
calendar you chose for that account, because it was deleted, its owner stopped sharing it, or it moved. The
account's other calendars keep working. Choose **Edit connection** next to the account, sign in again and pick
its calendars anew.

## Outlook Calendar sign-in fails

- **The sign-in asks for an administrator's approval:** your organization lets only administrators allow
  apps. Ask an administrator to allow Macro Deck, or to grant the **Calendars.Read** permission of an
  [app of your own](/guide/calendars/#use-an-app-of-your-own), then connect again.
- **The Azure portal does not let you register an app** with a personal Microsoft account: Microsoft only
  allows app registrations in a Microsoft Entra directory. Create one first, for example with a free Azure
  account, or sign in through Macro Deck's app by leaving **Advanced** empty.

With an app of your own:

- **Microsoft's sign-in page says the app is not configured for your account type** (AADSTS50194 or a
  similar message): the app's **Supported account types** do not include your account. For personal and
  work accounts, choose **Accounts in any organizational directory and personal Microsoft accounts**; for an
  app of a single organization, enter that organization's tenant under **Advanced** in the setup.
- **Microsoft says the application was not found** (AADSTS700016): check the **Application (client) ID**, and
  that you sign in with an account the app accepts.
- **The setup says Microsoft expects a client secret:** the redirect URI was added under the **Web**
  platform. Remove it there and add it under **Mobile and desktop applications**.
- **The browser cannot return to Macro Deck:** the redirect URI in the app registration must be exactly the
  one the setup shows, apart from the port.

## Google sign-in does not come back to Macro Deck

The browser shows an error from Google, or a page that cannot be reached, instead of returning to
Macro Deck after you allowed access.

- Check that the OAuth client's application type is **Desktop app**. Other types only accept redirect
  addresses you register yourself.
- When Macro Deck only accepts HTTPS, the **Redirect URI** in the setup starts with `https://`. Google may
  not accept a secure local address for a Desktop app client, and the browser may not trust Macro Deck's
  certificate for it. If signing in fails this way, set **Listener mode** in **Settings > Network** to
  **Use additional HTTPS port**, or turn HTTPS off while you connect the account, then start the setup
  again.

## Email sign-in failed

The IMAP setup says **The server refused the username or password**, or later **Integrations** shows
**Email sign-in failed** for an account and its Email Inbox widgets show **Offline**.

- **Two-step verification is on:** most providers, Gmail and iCloud Mail among them, refuse your normal
  password from other apps. Create an app password in your account's security settings and enter it as the
  password, see [Connect an IMAP account](/guide/email/#connect-an-imap-account).
- **You changed your password** or revoked the app password: choose **Edit connection** next to the account
  and enter the current one. The account keeps its name, so widgets, triggers and variables keep working.
- **The username is not your full email address:** most providers expect the whole address.
- **The account only allows OAuth**, as most Outlook.com and Microsoft 365 accounts do: Macro Deck cannot
  sign in to it yet.

## The email setup cannot connect

- **Could not connect to** the server **on port** ...: with **Custom server**, check the **IMAP server**, the
  **Port** and the **Security**. **SSL/TLS** goes with port `993` and **STARTTLS** usually with `143`; a mix,
  such as SSL/TLS on 143, fails. Use the incoming (IMAP) server from your provider, not the SMTP server for
  sending. With a listed **Email provider** the settings are filled in for you, so check that IMAP access is
  turned on in your account's mail settings and that your network does not block port `993`.
- **... did not answer in time:** the server name or the port is wrong, or a firewall blocks the port.
  Some networks block 993 and 143; try another network.
- **The security certificate ... could not be verified:** Macro Deck always checks the server's certificate
  and does not connect when it is expired, self-signed or issued for another name. Enter the server name
  exactly as the certificate names it, as your provider documents it. For a server of your own, give it a
  certificate from a public certificate authority, or trust its certificate in your operating system's
  certificate store.
- **... refused the sign-in:** followed by the server's own message. Do what it says: **Too many simultaneous
  connections** means other apps or other folders already use all the connections the provider allows for
  the account, see [The Email Inbox widget shows Offline](#the-email-inbox-widget-shows-offline); a message
  about an app password means you need one, see [Email sign-in failed](#email-sign-in-failed).
- **This account has no folder named** ...: folder names are those of the server, which can differ from what
  your mail app shows, especially for subfolders or in another language. Leave **Folder** at `INBOX` for the
  inbox.

## The Email Inbox widget shows Offline

The widget keeps its last emails and shows **Offline** under the count, or a warning sign in the header of a
small message list. In the full message list of a widget that shows one inbox, the line at the bottom says
why, for example **Cannot reach** the server; a widget that shows several inboxes says **Some inboxes can't
be reached right now**, and one whose inbox stopped answering altogether says **Can't reach this inbox right
now**. Problems you have to fix yourself also appear under **Integrations**, on
the **Email (IMAP)** page next to the account:

- **Cannot reach** the server, **Macro Deck keeps trying:** the computer is offline or the mail server is
  down. Macro Deck reconnects on its own and the widget catches up, including emails that arrived meanwhile.
  This one only shows in the widget, because it fixes itself.
- **Email sign-in failed:** see [Email sign-in failed](#email-sign-in-failed).
- **Email server refuses the connection**, with the server's own message, and Macro Deck keeps trying: the
  server turned the connection away for a reason other than the password. Most often it says **Too many
  simultaneous connections**: every folder you added keeps its own connection, and mail apps on your
  computer and phone use some too, while providers allow only a limited number per account. Close mail apps
  you do not need or remove folders you do not need from the Email (IMAP) page; the folder reconnects on
  its own once a connection is free. When the message asks for an app password, follow
  [Email sign-in failed](#email-sign-in-failed).
- **Email server certificate not trusted:** see
  [The email setup cannot connect](#the-email-setup-cannot-connect), then choose **Edit connection** next to
  the account and correct the server name.
- **Email folder missing:** the folder was renamed or deleted on the server. Choose **Edit connection** next
  to the account and enter its new name. Another folder counts as another inbox: pick it again in your
  Email Inbox widgets and Email triggers, and use its variables, which get a new name such as
  `email_work_2_unread_count`. See [Connect an IMAP account](/guide/email/#connect-an-imap-account).
- **The integration is turned off:** turn it on again under **Integrations**.

## Jellyfin does not connect or a button does nothing

- **Jellyfin server unreachable** under **Integrations**: check the address in the configuration, including
  the port and, behind a reverse proxy, the path such as `/jellyfin`. Macro Deck keeps retrying on its own.
- **Jellyfin sign-in rejected**: the API key was deleted or the password changed. Edit the configuration and
  enter a new API key, or the password to sign in again.
- **A press fails**: the Jellyfin client may not support that command, or nothing plays on it. Browser tabs
  usually cannot change the volume or mute. Try the Jellyfin app on that device.
- **A device is missing from the list**: Macro Deck learns a device when it first sees it connected while
  it can be remote-controlled. A client that cannot be controlled appears only in the variables, once it
  plays something. With a username and password, Macro Deck only sees the sessions of that account; use
  an API key to see everyone's.

## A variable that reads from a file stays unavailable

Check that the file exists at the exact path in the variable's **File settings**, and that it holds
what the variable's type expects: a number for a number variable, `true`, `false`, `1` or `0` for a
true/false one. Files larger than 256 KB are not read.

On macOS, files in **Documents**, **Desktop** and **Downloads** need permission. If macOS asked and
the request was declined, allow Macro Deck under **System Settings > Privacy & Security > Files and
Folders**, or keep the file in another folder.

## A video stream does not play

A video stream in a widget or a folder view shows a short message instead of the picture when it cannot
play:

- **This video stream cannot be played on this device**: the plugin serves the stream only as HLS, which
  many desktop browsers cannot play. Try a phone or tablet, Safari, or another device, and ask the plugin's
  creator to also offer MJPEG, which every device plays.
- **This video stream is unavailable right now** or **This video stream no longer exists**: the source is
  offline, or the plugin or its integration is not running. Check the integration's settings; the picture
  comes back on its own once the source is.
- **The picture stops after a moment and starts again**, or freezes on a camera that shows a still scene:
  Macro Deck disconnects a stream that sends nothing for 30 seconds, and the widget reconnects on its own.
  If it keeps happening, ask the plugin's creator to keep sending frames.
- **Some streams are blank while others play**, when many live video widgets are visible at once in a web
  browser: a browser loads only a few things at a time from Macro Deck over plain http. Show fewer live
  videos on one page, or open the web client over https.

## An animated icon shows a still image

What decides whether an animated icon, such as a GIF, plays is how large the animation is at the button's
size, not how long it runs. That is why one long GIF plays while a shorter, more detailed one does not:

- On Macro Deck's own buttons and sliders, an icon from an icon pack that would be larger than 16 MB plays
  at a smaller resolution instead, so it can look softer than a still image of the same size. The limit is
  8 MB on hardware devices, in the Companion app on Android 6 to 8 and in browsers that cannot show WebP
  pictures. Only an animation too large even at the smallest resolution shows its first frame.
- Widgets from plugins, images an action draws itself for a button, and action icons on hardware devices
  keep a limit of 2 MB, so the same GIF can animate on one button and show a still image on another.
- The Companion app on Android 6 to 8 shows a GIF still when it is wider or taller than 2048 pixels, or
  larger than about one megapixel, as a large image a widget or action draws can be.
- On a hardware device such as a Stream Deck, an animated SVG image plays when its animation is written
  with SVG's own animation elements, as the Music Player's marks are. An SVG that animates with CSS, such
  as the animated weather icons, or whose animations start one after another, shows a still image there.
  A device whose layout does not declare animated icons shows every animation still.

To make a large animation play, shorten it, crop it to the part that matters, lower its frame rate, or
reduce its colors before importing it again.

## An animated icon plays faster or slower than elsewhere

Macro Deck plays an animation at the speed its file states, in the web client, the desktop app and the
Companion app alike, and keeps that speed however many animations are on the deck. Two rules can make it
look different from an image editor:

- A frame stored as 10 ms or less shows for 100 ms, as in every web browser. An animation saved with
  frames "as fast as possible" therefore plays slower than the editor shows it. Save it with frames of
  20 ms or longer.
- A GIF counts time in hundredths of a second. Where Macro Deck shows an animated icon as a GIF, frames
  shorter than 20 ms, such as in an animation of 60 frames per second, are combined: the animation keeps
  its length but shows fewer frames. This concerns the Companion app on Android 6 to 8 and browsers that
  cannot show WebP pictures.

An animated PNG imported with an older version of Macro Deck may play at the wrong speed, because its
timing was not kept. Import it again to fix that.

## An animated icon has hard edges or missing parts

A GIF pixel is either solid or fully transparent, so soft shadows, glows and faint parts are lost in it. To
keep them, import the animation as an animated PNG or WebP. The Companion app on Android 6 to 8 and
browsers that cannot show WebP pictures, such as Safari before iOS 14, still get a GIF.

## An AI client cannot connect

First check that Macro Deck is running. If Macro Deck asks you to **Enter your recovery key** or says
**Macro Deck cannot reach your secret storage**, its key ring is locked and AI clients cannot connect
until you unlock it: see [a locked wallet or keyring](#on-linux-a-locked-wallet-or-keyring) or use your
backup recovery key. Then look for the case that fits.

- **It stopped connecting after you changed the port** in **Settings > Network**. Copy **Server
  address** from **Settings > AI clients** into your client's configuration again. The Claude Desktop
  extension finds Macro Deck on its own. A request that was running while Macro Deck restarted can fail
  once; ask again.
- **It runs on another computer and is refused (403 Forbidden), or cannot reach Macro Deck.** Turn on
  **Allow AI clients on other devices** in **Settings > AI clients**. Check that the configuration uses
  the network address of the computer running Macro Deck instead of `127.0.0.1`, and go through the
  network checks under [A device cannot connect](#a-device-cannot-connect).
- **It runs on this computer and is refused (403 Forbidden).** Its configuration uses this computer's
  network address. Copy **Server address** from **Settings > AI clients**, which uses `127.0.0.1`, or turn
  on **Allow AI clients on other devices**.
- **It is rejected (401 Unauthorized), or the extension says the access token was rejected.** The token
  was revoked or removed. Create a new token in **Settings > AI clients** and update your client's
  configuration, or install the Claude Desktop extension again from a new download.
- **Claude Desktop lost Macro Deck after a Macro Deck update.** The update closes the extension so it can
  replace Macro Deck. Turn the extension off and on again in Claude Desktop's settings, or restart Claude
  Desktop.

See [AI clients](/guide/ai-clients/) for how clients connect.

## An AI client cannot do something

The client usually shows the code Macro Deck answered with. The full list is in
[the developer reference](/reference/mcp/#common-error-codes).

- **It cannot ask you for a secret** (`ELICITATION_UNAVAILABLE`). Your client cannot open Macro Deck's
  secret page, so it cannot store a new secret. Secret references it makes up itself are refused
  (`FOREIGN_SECRET_REF`). Enter the secret in Macro Deck yourself, or use a client that supports URL
  elicitation.
- **The secret page says the request expired** (`SECRET_ENTRY_EXPIRED`). A secret page works once and for
  10 minutes. Ask the client to try again.
- **An action is refused** (`PROVIDER_BLOCKED`). Its provider is set to **Off** under **Actions AI clients
  may run** in **Settings > AI clients**.
- **An action that asks first did not run** (`CONFIRMATION_DECLINED`). You chose **Decline**, or the
  question in Macro Deck was not answered within 5 minutes. Ask the client to try again and answer the
  question.
- **The client says Macro Deck is waiting for your answer** (`CONFIRMATION_PENDING`). Your client cannot
  ask you itself, so Macro Deck asks in its own window. Choose **Allow** or **Decline** there, then tell
  the client to try again. If no question appears, open the Macro Deck window: the question shows only in
  the desktop app on this computer, and its notification may have been hidden by your system's
  notification settings.

## Installing on Linux

- **Macro Deck is not in the AUR:** use the RPM package or the AppImage, see
  [Installation](/guide/installation/#other-distributions).

## Emoji look different in the AppImage

The AppImage carries its own web engine, which stops with an error when it draws the colour emoji font that
recent Linux distributions install (Noto Color Emoji in its COLRv1 form). To prevent that, the AppImage hides
that font from its own window and uses a bundled copy of Noto Color Emoji instead. Emoji in the Macro Deck
window can therefore look slightly different from emoji in your other apps. Other programs, and the apps
Macro Deck starts, keep using your system fonts.

The DEB and RPM packages use your system's web engine and are not affected.
