---
title: Jira Cloud
description: How Macro Deck shows your Jira Cloud issues, searches and sprints, and creates, moves and assigns issues, with actions, variables and a widget.
---

Macro Deck connects to Jira Cloud sites with an Atlassian API token. You can add as many sites as you like, for
example one for work and one for a side project.

## Adding a site

Create an API token first: open [API tokens](https://id.atlassian.com/manage-profile/security/api-tokens) in
your Atlassian account and choose **Create API token**. Macro Deck acts with the permissions of the account the
token belongs to.

Then open **Integrations**, choose **Jira Cloud** and add a configuration. The first step connects to the site:

- **Configuration name**: how the site is called in actions and widgets, for example `Work`.
- **Jira site**: the address of your site, for example `https://your-team.atlassian.net`. You can also enter
  just `your-team`, or paste any page of the site; Macro Deck keeps only the address.
- **Email address**: the email address you sign in to Atlassian with.
- **API token**: the token you created.

Macro Deck checks the connection before it continues and tells you when the address is wrong, the site cannot
be reached, or the email address and token are rejected. The token is stored encrypted and is never sent to the
deck or a browser.

The second step chooses what Macro Deck keeps up to date:

- **Saved searches**: a name and a [JQL](https://support.atlassian.com/jira-software-cloud/docs/what-is-advanced-search-in-jira-cloud/)
  query for each search, for example `Open bugs` with `type = Bug AND statusCategory != Done`. Macro Deck
  checks every query with Jira before it saves them.
- **Tracked issues**: issue keys like `PROJ-123` whose status, summary and assignee you want as variables.
- **Sprint boards**: the scrum boards whose active sprints you want as variables. Choose as many as you like,
  or none; each board gets its own set of sprint variables. The field is missing on sites without Jira
  Software.
- **Refresh interval** under the advanced settings: how often Macro Deck asks Jira, 60 seconds unless you
  change it, at least 30 seconds.

Set up the configuration again to change any of this. The list of configurations shows for each site whether
it is connected; a site that rejects the token shows that it needs to be set up again.

## Examples

### Show your open issues and open them with one press

1. Add an **Action Button** with the label `{{ vars.jira_work_assigned_count }} open`, with your own
   configuration name in place of `work`.
2. Give it the action **Open in browser** and pick the **Jira site**.
3. Set **Open** to **Search results** and enter `assignee = currentUser() AND statusCategory != Done` as
   **JQL query**.

### Log a bug with one press

1. Add an **Action Button** with the action **Create issue**.
2. Pick the **Project** and the **Issue type**, and enter a **Summary**.
3. Turn on **Assign to me**. Optional: enter a variable under **Save issue key to variable** to get the new
   key, for example to show it on the button.

### Start work on an issue

1. Add an **Action Button** with the action **Assign issue to me** and enter the **Issue key**, for example
   `PROJ-123`.
2. Add **Move issue** below it with the same **Issue key**.
3. Under **Transition**, pick the one that leads to `In Progress`, or enter `In Progress`.

The key can come from a variable, so one button can work on the issue you created last.

### Count down the sprint

Use a label such as `{{ vars.jira_work_sprint_team_board_days_left }} days left`. The **Variables** page
lists the exact name for your board. For progress and the issues in one tile, add the **Jira Cloud** widget
with the **View** **Sprint**.

## Actions

Every action has a **Jira site** field for the site it uses. Fields that take an issue key accept variables.

| Action | What it does |
| --- | --- |
| Open in browser | Opens an issue, a project, a board or the results of a JQL search. For a board, pick one of the sprint boards set up for the site or type a board ID |
| Create issue | Creates an issue with a project, issue type, summary and optionally a description, priority, labels and more fields. It can assign the issue to you and save the new issue key to a variable |
| Move issue | Moves an issue through a workflow transition. Enter the transition name, like `Start progress`, or the status it leads to, like `In Progress`; case does not matter |
| Assign issue to me | Assigns an issue to the account Macro Deck signs in with |

**Additional fields** of **Create issue** takes a JSON object of further Jira fields, for example custom fields
like `{"customfield_10020": 5}`. They override the fields above it.

Pages open in the default browser of the computer Macro Deck runs on, not on the phone or tablet you pressed
the button on, and only right after a press. While the computer is locked, nothing opens and the button says
why.

An action fails with a message when the site cannot be reached, rejects the token, or refuses the request, for
example because your account is not allowed to move that issue.

## The Jira Cloud widget

Add the **Jira Cloud** widget to a folder and choose in its settings:

- **Jira site**: the site it shows. When you leave it empty, it shows the first one.
- **Title**: a title to show instead of the default one.
- **View**:
  - **My issues**: the number of your open issues and, on a larger widget, the most recently updated ones.
  - **Search**: one of the saved searches of the site, or a JQL query of its own.
  - **Sprint**: the active sprint of one of the sprint boards set up for the site, with its progress and the
    days left. Choose the board under **Sprint board**; when you leave it empty, the widget shows the first
    one.
  - **Single issue**: the status, summary and assignee of one issue.

Each issue shows a dot in the colour of its status category: grey for to do, blue for in progress and green
for done.

The list fills the widget, and its text grows with the widget. A widget one cell in size shows the number and
a two-cell wide widget two issues. A widget one cell wide shows four issues when it is two cells tall, seven at
three, ten at four and thirteen at five or more. A widget two cells or more in both directions shows four
issues when it is about square and more the taller it is: six on a 2x3 widget, nine on 2x4 and twelve on 2x5.
Every widget that lists issues shows how many issues match in its header.

When more issues match than the list has room for, the header shows the page you are on, for example 1/3;
on a widget one cell wide it takes the place of the title. Tap it, or press its key on a deck, to show the
next issues; after the last page it starts again at the first. The pages cover the first 50 matching issues.

Tap an issue in the list to open it in the browser on the Macro Deck computer. The widget runs no actions of
its own: to open the search or the sprint board in the browser, put the [Open in browser](#actions) action on
a key of its own.

When the site cannot be reached or rejects the token, the widget says so and shows no issues, so it never
shows old values as if they were current. It updates again by itself once the site is back.

## Variables

Each site gets its own variables, named after the configuration name it had when you added it, for example
`jira_work_assigned_count`. Renaming the configuration later keeps the names, so your buttons and scripts keep
working.

| Variable | Contains |
| --- | --- |
| `…_is_reachable` | Whether Macro Deck can currently reach the site |
| `…_assigned_count` | Your open issues, those not in a done status |
| `…_query_<search>_count` | The number of issues a saved search finds |
| `…_issue_<key>_status`, `…_status_category`, `…_summary`, `…_assignee` | The status, status category (`new`, `indeterminate` or `done`), summary and assignee of a tracked issue. The assignee is empty while nobody is assigned |
| `…_sprint_<board>_name`, `…_sprint_<board>_end` | The name of the board's active sprint and when it ends, as an ISO 8601 time |
| `…_sprint_<board>_total`, `…_sprint_<board>_done` | The issues in the board's active sprint and how many of them are done |
| `…_sprint_<board>_progress` | The done issues as a share of all issues, in percent |
| `…_sprint_<board>_days_left` | Full days until the board's sprint ends |

A saved search's variable is named after the search, for example `jira_work_query_open_bugs_count`, a
tracked issue's after its key, for example `jira_work_issue_proj_123_status`, and a sprint board's after the
board's name when you set it up, for example `jira_work_sprint_team_board_name`. Renaming a saved search
renames its variable, so update the buttons and scripts that use it. Two searches or boards whose names
differ only in punctuation get `_2`, `_3` added, and very long names are shortened; the **Variables** page
shows the exact names. Variables of searches, issues and boards you remove are deleted.

When several sprints of a board are active, the one ending first counts. Without an active sprint,
`…_sprint_<board>_name` is empty and `…_sprint_<board>_total` is `0`.

While a site cannot be reached or rejects the token, `…_is_reachable` is `false` and its other variables are
marked as unavailable until the site answers again.

## How often Macro Deck asks

Macro Deck asks each site for its data once per refresh interval, and every widget and variable of that site
uses the same answers. A widget showing a search, issue or board that is not part of the configuration adds
its own request to each refresh, only while the widget is on screen. After an action, the site is asked again
right away. While a site cannot be reached, Macro Deck tries again every 60 seconds, and when Jira asks it to
slow down, it waits as long as Jira tells it to.
