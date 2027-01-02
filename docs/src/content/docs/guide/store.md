---
title: Integrations, plugins and the Store
description: Connect Macro Deck to your apps and get more plugins, icon packs and themes from the Store.
---

Integrations connect Macro Deck to other apps and services. Many are built in, more come as plugins from
the **Store**. Everything in the Store is reviewed and signed before it is published.

## Examples

### Connect an app

1. Open **Integrations** in the sidebar and choose the app, for example **OBS Studio**.
2. Turn it on and follow its setup.
3. Its actions, variables, events and widgets now show up everywhere you build.

### Install a plugin

1. Open **Store** and search for it, or browse a category such as **Streaming**.
2. Open its page and choose **Install**.
3. Open it under **Integrations** to set it up, or use **Open settings** on its Store page.

### Update everything at once

**Installed** at the top of the Store shows waiting updates. Choose **Update all**.

## Integrations

Integrations connect Macro Deck to other apps: OBS, Home Assistant, Voicemeeter, Spotify,
[SoundPad](/guide/soundpad/), [Voicemod](/guide/voicemod/), [AutoHotkey](/guide/autohotkey/), Twitch, [YouTube](/guide/youtube/), [Jellyfin](/guide/jellyfin/), Discord,
[Discord Webhooks](/guide/discord-webhooks/), Google Calendar,
Outlook Calendar, [email over IMAP](/guide/email/#connect-an-imap-account), [AdGuard Home](/guide/adguard-home/), [Jira Cloud](/guide/jira/), [GitHub](/guide/github/),
[Steam](/guide/steam/), [Game Performance](/guide/game-performance/), [Ping](/guide/ping/), [Wake on LAN](/guide/wake-on-lan/), [Clipboard](/guide/clipboard/),
[File System](/guide/file-system/) and
more. Turn on the ones you use under **Integrations**.

![The Integrations page listing ADB, Discord, Email (IMAP), Google Calendar, Home Assistant, HTTP, Jellyfin and Keyboard, with HTTP, Jellyfin and Keyboard turned on](../../../assets/guide/integrations.png)

Open an integration or plugin to see what it provides. **Capabilities** on its **Overview** lists everything
it brings along with how many of each, for example 12 actions, 3 widgets or 2 batteries; choose a row to open
its page. **Actions** and **Variables** have their own tabs, and so do **Events** and **Widgets** when the
integration has any. **Widgets** shows a preview of each widget the integration adds. Data the integration
reads for you gets a page to look at it: its **Batteries** with their charge, its **Calendar** accounts,
calendars and upcoming events, its **Email Inbox** with unread counts and the latest messages, its
**Weather** locations and its **Music Player**. When an integration has two or more of these, they share
one **Data** tab with a list to switch between them. The pages update by themselves while you watch, and say
so when the integration is turned off or still starting instead of showing an empty list. **Devices** opens
the **Devices** page.

## The Store

The **Store** offers more plugins, icon packs and themes. Everything published there is reviewed and signed
first.

Plugins, icon packs and themes in the Store are made by the community. The first time you open the Store, a notice
explains that the creator of an item is responsible for it when something fails or doesn't work: rate the item,
open an issue in its repository or report it, using the links on its page, and don't open issues about Store items
in the Macro Deck repository. Everything in the Store is subject to the **Store guidelines**; the notice and the
bottom of every Store page open them, next to the imprint and privacy policy. **Got it** hides the notice for good.

**Discover** opens with a search box and a chip for each kind of item (**All**, **Plugins**, **Icon packs**,
**Themes**) with how many there are. Under those, a chip for each Store category that has items of that kind, such as
**Music** or **Streaming**, lists only that category; choose it again to see everything. Below it, every item
is listed as a card showing its kind, rating, installs, quality score and whether it is **New** (published in
the last 30 days) or recently **Updated**. The list is sorted by **Most popular** unless you pick another order or search.
Once the Store has enough items, rows for **Featured**, **Popular** and **New & updated** appear above the
list, each item in at most one row. Searching also finds items by their tags. **Only available for this
platform** hides items that do not run on your computer, and it stays on until you turn it off; a note says
how many items it hides, with **Show all** next to it. Going back from an item's page returns to the list as
you left it: the same search, kind, category, order and scroll position.

The **⋮** menu at the top right of the Store has **Refresh Store** and **Store settings**. **Refresh Store**
fetches the latest catalog and opens a log of each step as it happens. Macro Deck also refreshes on its own
a few seconds after it starts and then once an hour. While a refresh runs, the Store header says
**Refreshing…** in every window, and choosing **Refresh Store** again opens the log of that refresh instead of
starting a second one. If the Store still hands out an older catalog than the one Macro Deck already has, as
can happen right after the Store was updated, the log says so and Macro Deck tries again a few times over about
five minutes before it reports a failure. When the log says nothing is new, **Force refresh** at the bottom of
the log discards the copy of the catalog on your computer and downloads it again, for example when the Store
shows entries that look outdated. The old copy stays in use until the new one has been checked. **Store
settings** opens **Settings > Store**.

**Installed** at the top of the Store lists the Store's plugins, icon packs and themes you have installed, with
their version and any update waiting for them. While updates are waiting, **Installed** shows how many. Update one
at a time from its card, or all at once with **Update all**. After an update downloads, the card shows
**Installing…** while Macro Deck backs up, installs and restarts the plugin, then the version that is now
installed. See [Updates](/guide/updates/#extension-updates) for update notifications and automatic updates.

Icon packs from the Store are read-only on the **Icon Packs** page. You can use their icons on your buttons
and export the pack, but you can't rename, import, or delete icons in it, or edit its name and details.
Deleting the pack there uninstalls it from the Store. To change the icons, export the pack and import the
copy as a pack of your own.

Themes from the Store are read-only under **Library > Themes** as well. To change one, duplicate it and edit the
copy. An update replaces only the Store theme, never your copy or a theme you made or imported. If you uninstall the
theme in use, Macro Deck switches to its default theme. See [Themes](/guide/themes/).

An exported pack has a size limit: at most 29,995 icons, and only so much text
for the icons' names and details. When a pack is larger, Macro Deck tells you it is too large to export; split
it into smaller packs.

An item's page shows its screenshots and, in the details beside it, whether it runs on your platform. A theme's
details also say whether it is made for dark mode, light mode or both. Below the
screenshots, tabs show more about it:

- **Description** is the creator's description of the item.
- **Issues** lists the open issues of the item's GitHub repository, with their number on the tab, and
  **New issue** opens GitHub in your browser to report a problem. To show them, Macro Deck asks GitHub for
  the open issues when you open the page. Items without a GitHub repository have no issues to show.
- **Versions** lists every version, five per page, with its release date and release notes, and their
  number on the tab.
- **Dependencies**, on a plugin's page, lists the packages the selected version was built with, with their
  number on the tab: the ones it uses directly, and the packages those pull in under a collapsed list. A
  version whose creator published no dependency list says so; that does not mean it has none.
- **Code**, when the item names its source repository, opens it in your browser, at the state of the selected
  version when its creator published where it was built from.

The share button next to the install button copies a link to the item's Store page.

The page also lists **Links** its creator provides, such as its **Homepage**,
the source repository, documentation or a place to report an issue. They open in your browser.

An item in a Store category lists it under **Categories**, and any other tags its creator gave it under
**Tags**; select one to see every item in that category or with that tag.
At the bottom, **You might also like** suggests items you have not installed that run on your computer: first
those that share tags with it, then others from the same creator and of the same kind. Going back from a suggestion
returns to the item you opened it from.

Under **AI**, the page shows what the creator declares about artificial intelligence: whether the item lets
you interact with an AI system, generates content with AI, or contains images, sounds or texts created with
AI, and which AI services it uses. Next to its name, an item that uses AI is marked **Uses AI**, and one that
only contains content created with AI, such as an icon pack with AI-created icons, is marked **Made with AI**. If the
creator has not declared anything, the page says so; that does not mean the item uses no AI.

For your own icon packs, select **Edit** on the pack under **Library > Icon Packs** (or **Edit pack** in its
menu) and set **AI-created icons**. The setting is saved in the exported pack. When you merge a pack that
contains AI-created icons into one of yours, your pack is marked as containing them too.

To install an older version, pick it under **Version** next to the install button. The latest version is
selected by default. The button then says **Install**, **Update to** or **Downgrade to** that version, and a
downgrade asks you to confirm first. Versions that cannot be installed on your computer stay in the list but
cannot be selected. Whether a version works with your Macro Deck version is only known once it is downloaded:
if it needs a newer Macro Deck, the Store says so and offers **Check for updates** instead of **Retry**.
**Versions** lists every version with its release notes and lets you select one there too. See
[Updates](/guide/updates/#extension-updates) for how an older version affects automatic updates.

Select the publisher's name on a card or an item's page to see everything that publisher offers. An installed
plugin's page has **Open settings**, which opens its integration; its back arrow returns to the Store page. An
installed icon pack's page has **Open in Library**. An installed theme's page has **Use**, which switches to the
theme, and **Open in Library** once it is in use. The other way round, a plugin's page under
**Integrations** and a Store icon pack or theme under **Library** have **View in Store**, for the
description and release notes. An installed plugin is uninstalled from the **General** details of its page
under **Integrations**, or from its Store page. Uninstalling a plugin also removes the variables it provided.
On its **Integrations** page you can also tick **Also delete the plugin's stored data**: that deletes the
plugin's own files and the accounts and connections set up for it, saved sign-ins included, and removes the
devices it added from the **Devices** page (see [Devices](/guide/devices/)). Uninstalling from the Store keeps them,
so a later reinstall picks up where you left off. If one of its files is still in use, the
plugin stays installed and a message says its data could not be deleted; close whatever uses it and try again.

A `macrodeck://` link to an item opens its page in Macro Deck, and a message appears if the item is no longer
in the Store. See [Store links](/reference/store-links/) for the details, including the AppImage limitation.

The Store footer links to the **Creator Portal**, where you can publish your own plugins, icon packs and themes, and to
the imprint and privacy policy.

Store items show their star rating and how many times they have been installed. The install count
leaves out updates and repairs, and appears once an item has been installed at least once. An item's
page lists its **Ratings and reviews**, which anyone can read. When the creator has answered a review,
their reply appears under it as a **Developer response**. To rate or review an item yourself, sign in
with your Macro Deck Account under **Settings > Account** and install the item first: only items you have
installed can be rated. When you sign in, and whenever you install something while signed in, Macro
Deck records your installed Store items for your account so you can rate them. If ratings or install
counts cannot be reached, the Store keeps working without them.

Store items also show a quality score from 0 to 100, with a coloured dot for its class: green for
**Excellent**, blue for **Good**, orange for **Fair** and red for **Poor**. An item's page names the class
next to the score. Hold the pointer over the score for a short explanation. The score is
calculated automatically from the item's ratings, how well it is maintained, its compatibility, automated
checks, its documentation and how popular it is. It is a hint and nothing more: it is no security verdict,
and it does not change how the Store sorts, filters or recommends items. An item with too little data for a
score, such as a brand-new one, shows none. Like ratings, the score is left out when it cannot be reached.

While you are signed in, Macro Deck occasionally asks you to rate one of your installed Store items. The
dialog shows the item and five stars; choose a star and **Submit** to send the rating, or add a written
review if you like. **Not now** closes it without rating, and the item can come up again later. Macro
Deck only asks about items you installed at least 7 days ago and have not rated yet, asks about one
item at a time, and waits at least 5 days after a prompt was shown before it asks again. Updating an
item does not restart the 7 days. Turn the prompt off with **Ask me to rate installed extensions** in
**Settings > Store**.

To report a Store item, open its page and choose **Report this item** below the details.
To report a review, choose **Report** next to it. Pick a reason and, if you like, add details;
**Other** needs a short description. Reporting needs a Macro Deck Account sign-in, and each review
can be reported once per account. Reports go to the Macro Deck moderators and do not hide
anything on their own: the item or review stays visible until a moderator has looked at it. Reporting
Store items only works once the Store supports it; until then, Macro Deck tells you it is not
available.

### Tests

A plugin creator can invite you to test a plugin before it is reviewed. The invitation arrives by
email; accept it in the Creator Portal with the same Macro Deck account you use in Macro Deck. While
you are signed in under **Settings > Account**, **Tests** appears at the top of the Store next to
**Installed**, listing every plugin you test. Each plugin starts collapsed and shows how many test
builds it has; select it to see its builds, newest first.

Test builds are not reviewed or signed by Macro Deck: they come straight from the creator and may be
unstable. Choosing **Install** or **Install test build** asks you to confirm that first. A test build
replaces the version of the plugin you have installed, including one from the Store, and the build
that is currently installed shows as **Installed**.

While a test build is installed, the plugin is marked **Test build** under **Tests**, **Installed** and
**Discover**. If the plugin is also published in the Store, **Return to Store version** installs its
current Store release in place of the test build.

### Withdrawn versions

The Store can withdraw a single version of an item, for example when that version turned out to be unsafe.
A withdrawn version is marked **Withdrawn** under **Version** and cannot be installed; the other versions
stay available. If the version you have installed is withdrawn, its card is marked **Version withdrawn**, its
page says why and may name a suggested replacement, and Macro Deck shows a warning notification. Update to
the latest version from its card, or open its page to go back to the latest version with **Downgrade to**
when the latest version is older than yours, or uninstall it.

When the latest version of an item is withdrawn, the item disappears from the Store and can no longer be
installed or updated. If you have it installed, it stays under **Installed**, marked **Removed from the
Store**, and its page says why; you can still uninstall it there.
