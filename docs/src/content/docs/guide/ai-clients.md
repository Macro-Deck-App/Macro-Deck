---
title: AI clients
description: Connect Claude Desktop, Claude Code, VS Code or another AI assistant to Macro Deck, and control what it may do.
---

AI assistants such as Claude or VS Code can work with your Macro Deck setup through the Model Context
Protocol (MCP): look at your profiles, folders, buttons, scripts and automations, build new ones, and run
actions. They never see your secrets. Everything is set up in **Settings > AI clients**.

By default only AI clients on the same computer as Macro Deck can connect. To use one on another
computer, turn on **Allow AI clients on other devices**, as described [below](#use-an-ai-client-on-another-computer).

![The AI clients settings with the server address, an access token with an action it may always run, and the actions AI clients may run](../../../assets/guide/mcp-settings.png)

## Create an access token

Every AI client connects with an access token.

1. Open **Settings > AI clients** and choose **Create token** under **Access tokens**.
2. Give it a name you will recognize later, such as the client or computer it is for, and choose **Create**.
3. Macro Deck shows the token value once. Connect your client now, as described below, then choose
   **I've copied it**.

Macro Deck keeps only a fingerprint of the token, so it cannot show the value again. If you lose it,
create a new token. A token does not expire; it works until you revoke it.

![A new token shown once, with Download for Claude Desktop, the AI client choice and the client configuration for Claude Code](../../../assets/guide/mcp-token-reveal.png)

## Connect Claude Desktop

While the new token is shown, choose **Download for Claude Desktop** and save the file `macro-deck.mcpb`. Open it, for example by double-clicking it, and Claude Desktop installs Macro Deck
as an extension. Macro Deck must be running whenever Claude uses it.

The button appears only when Macro Deck runs as the installed app on macOS or Windows, the systems Claude
Desktop runs on. A [portable copy](/guide/installation/#portable-mode-windows) does not offer it: connect
Claude Desktop with the client configuration below instead.

The file holds no secret. Macro Deck keeps the token in your system's credential store (the Keychain on
macOS, Credential Manager on Windows), only on this computer, and the extension reads it from there. If
Macro Deck cannot save it there, the download fails instead.

The extension keeps working when Macro Deck restarts on a different port. After you revoke its token, it
stops working: create a new token and install the extension again from the new download.

Revoking or removing the token also deletes it from the credential store. Removing the extension in
Claude Desktop or uninstalling Macro Deck does not, so revoke the token you no longer use, best before
you uninstall.

## Connect Claude Code, VS Code and other clients

While the new token is shown, choose your client under **AI client**, then copy **Client configuration**:

- **Claude Code**: a `claude mcp add` command. Run it in a terminal.
- **VS Code**: an entry for your `mcp.json`. Paste it into the file, or merge its `servers` entry into the one
  that is already there.
- **Other clients**: an `mcpServers` entry that most other MCP clients accept in their configuration file.

Macro Deck never edits a client's configuration for you.

These configurations contain the address under **Server address**, which uses the port shown in
**Settings > Network**. It stays the same until you change that port.

## Use an AI client on another computer

1. In **Settings > AI clients**, turn on **Allow AI clients on other devices**.
2. In the client's configuration, replace `127.0.0.1` with the network address of the computer running
   Macro Deck, and allow Macro Deck through its firewall as for your other devices.

While the switch is on, the access token is what keeps other people in your network out, so treat it
like a password. Network connections are not encrypted unless HTTPS is turned on in **Settings >
Network**, so on a network you do not trust the token and any secret you type in for the client can be
read. Leave the switch off if all your AI clients run on this computer: then a token that gets out cannot
be used from another device.

Turning the switch off disconnects AI clients on other devices right away. If you had created an access
token before this switch existed, it starts turned on after the update, so a client on another computer
keeps working; turn it off if all your clients run on this computer.

## What an AI client can and cannot do

An AI client can read your setup, create and change widgets, folders, profiles, scripts and automations,
make [icon packs](/guide/icons/) and [themes](/guide/themes/) and switch to a theme, run actions and
scripts, and trigger events. It cannot:

- read a secret, a password, a backup or its recovery key, or the settings of an integration;
- run an action of a provider that is set to **Off**;
- change icon packs from the Store or a plugin, themes from the Store or the built-in themes. It can make a copy of
  such a theme;
- read a file on your computer or load a picture from the internet through Macro Deck.

When the client needs a new secret, for example a webhook URL, Macro Deck opens a page in your browser and
you type the value there. The client only gets a reference to the stored secret, never the value. The
page works once and for 10 minutes. A step that uses a stored secret still needs your
[approval](/guide/tips/#approvals) after an AI client changed it, like any other change.

![The Macro Deck page where you enter a secret an AI client asked for, here a webhook URL](../../../assets/guide/mcp-secret-entry.png)

### Pictures

For an icon or a theme the client can send a picture itself. If it cannot, it gives you a link: open it, choose
the picture on the page and select **Add picture**. The link works once and for 10 minutes, with SVG, PNG,
JPEG, WebP and GIF files up to 64 MB.

![The Macro Deck page where you choose a picture an AI client asked for](../../../assets/guide/mcp-image-upload.png)

## Actions AI clients may run

Under **Actions AI clients may run** you choose for each provider:

- **Allow**: AI clients run its actions directly.
- **Ask first**: Macro Deck asks you before every one of its actions and runs it only if you agree.
- **Off**: AI clients cannot run its actions.

Where the question appears depends on the client:

- A client with its own confirmation dialog shows the question there.
- Some clients open a Macro Deck page in your browser instead, where you choose **Allow** or **Decline**.
  The page works once and for 5 minutes.

  ![The Macro Deck page asking you to allow or decline an action an AI client wants to run](../../../assets/guide/mcp-confirm.png)

- A client that can do neither, such as Claude Desktop, gets the question in Macro Deck itself: a window
  opens in the app, together with a notification. Choose **Allow** or **Decline** there. If you answer
  within 45 seconds, the action runs right away. Otherwise the client is told that Macro Deck is waiting
  for you, and the action runs when the client tries again after you allowed it. The question stays open
  for 5 minutes.

Nothing runs until you answer.

![The Macro Deck window asking you to allow or decline an action Claude Desktop wants to run](../../../assets/guide/mcp-confirm-in-app.png)

When the question is only about actions, you can tick **Always allow these actions for** the client. From
then on that client runs them without asking; other clients still ask. Each token lists its always
allowed actions under **Always allowed**, and **Remove** makes Macro Deck ask again. Revoking the token
removes them too. A provider set to **Off** stays off.

**Default** keeps Macro Deck's choice, shown next to it. Built-in actions that run programs and scripts,
press keys, use files or the network, or shut the computer down ask first by default, and so does every
plugin action. The setting also covers actions that a script or automation runs when an AI client starts it.

## Undo changes

You can ask the AI client to undo its changes. Macro Deck keeps the last 20 changes of all AI clients
together. Changes that delete something are kept apart for up to 30 days (the last 100 of them), so
later changes cannot push a deletion out of reach. Restoring a backup clears them all. Anything you
edited yourself since the change stays as it
is. Deleted icons, icon packs and themes come back too. The details are in [the developer reference](/reference/mcp/#undo).

## Connected clients and revoking a token

**Connected clients** lists the clients that are connected right now, with the token each one uses.
**Refresh** updates the list.

**Revoke** next to a token disconnects every client using it immediately, and the token stops working for
good. A revoked token can then be removed from the list.

## Problems

See [Troubleshooting](/guide/troubleshooting/#an-ai-client-cannot-connect).
