---
title: AI agents
description: See what your AI agents are doing, answer their questions from the deck and keep an eye on your usage limits.
---

Macro Deck can show the sessions of AI agents, such as coding assistants and background tasks, and the usage
limits of their accounts. When an agent asks for something, for example whether it may run a command, you can
answer from your deck.

:::note
This page is about showing AI agents on your deck. To let an AI assistant work with your Macro Deck setup, see
[AI clients](/guide/ai-clients/).
:::

![Six AI agent widgets: two AI Agent Session widgets waiting for an answer, an AI Agent Overview, an AI Agent Usage widget with four limits, and two AI Agent Usage Limit widgets as a ring and a bar](../../../assets/guide/ai-agent-widgets.png)

## Connect an agent

Macro Deck itself does not connect to any AI service. A plugin does, and the widgets work with every plugin
that supports AI agents. Install one from the [Store](/guide/store/) and set it up under **Integrations**.
Until then the AI agent widgets are not offered when you add a widget. Each widget appears once a plugin
reports what it shows: **AI Agent Session** needs sessions, **AI Agent Overview** sessions or requests,
**AI Agent Usage** and **AI Agent Usage Limit** need usage. Widgets you already placed stay where they are and say that their
provider is not available until the plugin is back.

What you see depends on the plugin: some report sessions and questions, others only usage. The page of the
integration under **Integrations** lists what it reports under **AI Agents**.

## AI Agent Overview

Lists the sessions of your agents with what they are doing. Sessions that wait for you come first, followed by
those with the latest activity. Press a session to see its details, or its open request.

- **Providers** limits the widget to some of your integrations. Leave it empty to show all.
- **Agents** limits it to some agents, for an integration that runs several. Leave it empty to show all.
- **Show finished sessions** also lists sessions that are done.

Each session shows the icon of its integration, or the agent's own icon when the integration has one per
agent.

## AI Agent Session

Shows one session larger, with its status, what it is doing right now and its open requests. Under **Show**,
choose one session, or let the widget show the sessions that match a filter by provider, agent, type, status
or project. When several match, step through them on the widget.

## Answer a request

When an agent asks for something, the session shows that it is waiting for you. Press it to open the request
on the device you pressed it on. Depending on the request you approve or deny it, choose options or enter a
text.

- The request disappears from all your devices as soon as it is answered, here or in the agent itself.
- Macro Deck never answers for you. A request that expires, or whose plugin stops, simply disappears.
- If a request is marked as shortened, read the full request in the agent before you answer.
- If Macro Deck cannot tell whether an answer arrived, it says so and does not send it again. Check in the
  agent.
- While your computer is locked, requests cannot be answered.

Where the agent supports it, a session's details also let you send a prompt and stop, pause or resume it.

### Turn off answering for a widget

Turn off **Allow answering and control** in a widget's settings to make it view-only, for example on a deck
that others can reach. It then still shows sessions and requests, but nobody can answer, send prompts, or
stop, pause or resume a session from it.

## AI Agent Usage

Lists the usage limits of your accounts with how much is used and when they reset. A limit that applies to one
model or session says which. Under **Accounts**, choose which accounts to show.

## AI Agent Usage Limit

Shows a single limit as a **Ring** or a **Bar**. **Value** decides whether it counts what is **Used** or what is
**Remaining**. Without a chosen limit it shows the first one available.

The widgets take the colour of the integration for running sessions, rings and bars. Pick another under
**Accent color** in a widget's settings; waiting, warnings and errors keep their own colours.

When an integration is not connected, its widgets keep the last known sessions and limits and mark them as
**Not connected**. Limits turn gray and, where there is room, show when they were last updated.

## Variables

Macro Deck keeps variables with the open requests, the running and waiting sessions and every usage limit,
so a key or an automation can react to them. See [AI agent variables](/guide/variables/#ai-agent-variables).
