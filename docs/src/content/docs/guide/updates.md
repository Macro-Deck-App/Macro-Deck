---
title: Updates
description: How Macro Deck checks for, downloads and installs updates, and what changed after one.
---

Choose how Macro Deck handles new versions in **Settings > About**, under **Updates > Automatic updates**.
**Check for updates** in the same place works in every mode.

| Mode | What happens when a new version is out |
| --- | --- |
| **Off** | Nothing. Macro Deck only looks for updates when you check yourself. |
| **Notify only** | Macro Deck tells you with a notification and installs nothing until you choose to. This is the default. |
| **Automatic** | Macro Deck downloads the update in the background and installs it when you quit Macro Deck. Windows and macOS only. |

A [portable copy](/guide/installation/#portable-mode-windows) of Macro Deck never installs updates itself and
has no **Automatic** mode: when a new version is out, it points you to the download page. Download the new
portable `.zip`, quit Macro Deck, replace the program files and keep the `Data` folder.

If Macro Deck cannot reach the update server, for example while you are offline, a notification says it could
not check for updates. You see it once: while checks keep failing, Macro Deck does not warn again until a check
succeeds or Macro Deck restarts. **Check for updates** tries again right away.

## Automatic installs

An automatic download finishes quietly: no dialog opens and nothing restarts while you work. The next
time you quit Macro Deck, it installs the update before it closes. The new version runs from the next
start, which shows what's new.

Quit with **Quit** in the tray icon's menu, or on macOS with **Macro Deck > Quit Macro Deck** (Cmd+Q).
Quitting takes a little longer then: the update window opens and shows Macro Deck making the backup set in
**Settings > Backups** and installing the update, and on Windows the installer's progress window shows briefly.
If the install fails, the update window says why, and Macro Deck quits when you close it or after 30 seconds. If the backup takes longer than
two minutes, Macro Deck quits without installing and downloads the update again at the next start. If
that happens every time, install the update with **Install now** instead.

The update is not installed when:

- you only close the Macro Deck window: Macro Deck keeps running in the background and the update keeps
  waiting;
- you quit from the macOS Dock, log out, or shut down the computer while Macro Deck is running. The
  download is then repeated after the next start.

To install it sooner, open **View details** in **Settings > About** and choose **Install now**.

Switching the mode away from **Automatic** keeps the downloaded update until Macro Deck quits, but no
longer installs it on quit.

## When the Macro Deck window is closed

Macro Deck keeps checking for updates while it runs in the background, for example after it started with
your computer or after you closed its window. When it finds a new version then, it never opens a window or
a dialog on its own, so whatever you are typing or playing is not interrupted. Instead:

- a system notification says which version is available, once per version while Macro Deck runs. If your
  system holds notifications back, for example during Focus or Do Not Disturb, the tray icon still shows the
  update;
- the Macro Deck icon in the system tray or menu bar shows the update, see below;
- the notification in the Macro Deck window shows it the next time you open it.

To see the release notes and install, open **Update to** in the Macro Deck icon's menu.

- In **Notify only**, choose **Download & install** in the update window. The window shows the download, then
  Macro Deck restarts to install the update.
- In **Automatic**, Macro Deck shows no notification. The update downloads in the background and installs
  when you quit Macro Deck.
- **Later**, or closing the window, leaves the update for now. The tray icon keeps showing it.

If an update cannot be downloaded or installed, the **Software update** dialog says so and points to
[macro-deck.app/download](https://macro-deck.app/download), where you can download the latest version
and install it by hand. If the dialog keeps failing on Windows, open the update from the tray icon's
menu instead: that window does not depend on the main window's connection to Macro Deck.

While an update is waiting, the Macro Deck icon in the system tray or menu bar shows a large arrow badge in
its top-right corner, which goes away once Macro Deck is up to date. On Windows and macOS, the icon's tooltip
names the new version. The icon's menu starts with an **Update to** entry, marked with the same badge, that
opens the update window right away and brings it to the front.

With **Before Macro Deck updates** turned on in **Settings > Backups**, Macro Deck makes a backup before it
installs. The update window shows the backup with its progress and, once it can be estimated, the time left,
before it says the update is installing. The Macro Deck window shows the same as step 1 of 2, the backup, and
step 2 of 2, the install. **Cancel update** in either window stops the backup and leaves the update
uninstalled; you can install it again later. See [Backups](/guide/backups/).

While Macro Deck asks for the recovery key when it starts, it cannot read its data and so cannot make a
backup. An update you install then goes ahead without one, and the update window says so, as does a system
notification if your system shows it.

## Extension updates

Plugins, icon packs and themes from the Store have their own updates, set in **Settings > Store**.

- **Notify about updates** shows a notification when a new version of an installed plugin, icon pack or
  theme is out. It is on by default. Macro Deck tells you about each version once per session; a notification
  you dismiss comes back only when a newer version appears. Opening it shows **Installed** in the Store.
- **Update extensions automatically** installs new versions on its own, then shows one notification
  listing what was updated, or what failed. It is off by default. An automatic update that failed is not
  retried until Macro Deck restarts; update it from **Installed** instead.

If you install an older version of a plugin, icon pack or theme on purpose, or any version other than the latest,
Macro Deck keeps it: automatic updates and update notifications skip that item until you update it yourself,
from its page, its card or **Update all**. **Installed** still shows the newer version as available.

Macro Deck never offers or installs an update to a version the Store has withdrawn. If the version you have
installed is withdrawn, a warning notification says so, whether or not **Notify about updates** is on; see
[Withdrawn versions](/guide/store/#withdrawn-versions).

A failed install or update offers **Retry** only when trying again can help, for example after a download
failed. When the item needs a newer Macro Deck, the Store offers **Check for updates** instead; when it does not
run on your platform or version, it says so without a button to try again.

Automatic updates only replace plugins, icon packs and themes you installed from the Store. A plugin you
installed from a file, or one installed from the Store before this setting existed, is announced instead;
update it once from the Store to include it. Profile templates are never updated automatically.

With **Before plugin updates** turned on in **Settings > Backups**, Macro Deck makes one backup before a
batch of plugin updates. The Store shows this as its own **Backing up** step, with its progress and a **Cancel** link that stops the
update, before the update installs, so
an update takes longer than a first-time install of the same plugin. Turn the setting off if you would
rather not wait for it.

## Store download statistics

When Macro Deck downloads a plugin, icon pack, theme or profile template from the Store, for a first install, an
update or a reinstall, it tells the Store which of the three it is, so downloads can be counted per
version. An update or reinstall also sends the version you had installed. Replacing an installed version with an older
one counts as an update. Each install or update action gets
its own temporary ID, which a retry of that action reuses so it is counted once.

The download sends no account, device or installation ID, and no list of your other extensions. Test builds
and plugins installed from a URL or file send none of this.

## What's new

The first time Macro Deck starts after an update installed from within the app, it shows the release notes
of the new version once. An update installed by running a downloaded installer yourself shows nothing.

## Announcements

The Macro Deck team occasionally publishes news, for example about a new release or a change you should know
about. Macro Deck looks for it when it starts and every few hours, and shows each announcement once, after
**What's new** and never in front of a dialog you opened. **Got it**, or closing it any other way, marks it as
seen, and it does not come back, not even after restoring a backup. Links in an announcement open in your
browser.

A new installation only shows an announcement published in the last two weeks. If Macro Deck cannot reach the
Macro Deck servers, nothing is shown and it tries again later.

## Do you like Macro Deck?

Once Macro Deck has been installed for 7 days, it asks you one time whether you like it. The question appears
when you open Macro Deck, after **What's new**, any announcement and any Store rating request, and never in front
of a dialog you opened. Answer **Yes!** and you can give Macro Deck a star on GitHub; answer **Not really** and
you can give feedback on GitHub. Whatever you choose, including closing the dialog, Macro Deck does not
ask again. Restoring a backup does not bring the question back, but a new installation that you restore a backup
into asks once more after its own 7 days.

## Release notes

Macro Deck loads the release notes from the version's
[GitHub release](https://github.com/Macro-Deck-App/Macro-Deck/releases) when it finds an update. If GitHub cannot
be reached, for example behind a firewall or a proxy that inspects secure connections, the update dialog, the
update window and **What's new** show **Read the release notes on GitHub** instead, which opens the release in
your browser.

## Linux

On Linux, Macro Deck never installs updates itself. It tells you that a new version exists, and you update
through `apt` or the package you installed. The update window and the tray entry still show the release
notes, with the `apt` command or a link to the download page instead of an install button. See [Installation](/guide/installation/).
