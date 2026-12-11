---
title: GitHub
description: Connect GitHub or GitHub Enterprise Server accounts and show issues, pull requests, workflow runs, notifications, releases and more as widgets, variables and triggers, and create issues and run workflows from a button.
---

The **GitHub** integration shows what happens on GitHub on your deck: your contributions, issues, pull
requests and review requests, GitHub Actions runs, notifications, repository numbers, releases, deployments,
security alerts and GitHub's own status. Its actions open GitHub pages, create issues, start, rerun and cancel
workflow runs and mark notifications as read. It works with github.com and with GitHub Enterprise Server, for
as many accounts as you like.

## Connecting an account

Open **Integrations**, choose **GitHub** and add a configuration. The first step, **Connect GitHub**, asks:

- **Configuration name**: how the account is called in widgets, actions and triggers and in its variable
  names, for example `Work`.
- **Sign-in method**: **Sign in with GitHub** or **Use a personal access token**.
- With **Sign in with GitHub**, the four access switches described below.

### Sign in with GitHub

This is the default. Macro Deck shows a code and an **Open GitHub** link. Open the link, sign in, enter the
code and approve access for Macro Deck, then come back and continue. The code expires after the time the step
shows; when it has expired, Macro Deck shows a new one. If you continue before you have approved, the step says
it is **Waiting for GitHub**; finish on GitHub and continue again. If you decline on GitHub, the setup starts
over.

### Use a personal access token

Choose **Use a personal access token** and paste the token into **Personal access token**. **Create a token on
GitHub** opens the token settings on github.com. Both kinds of token work:

- A **classic** token has scopes. Select the scopes for what you use, as listed in the table below.
- A **fine-grained** token has permissions per repository. Give it read access to the repositories you use
  and the permissions in the table below. GitHub does not let fine-grained tokens read notifications, so the
  notifications widget, variable and trigger and **Mark notifications as read** say they are not available
  with a fine-grained token. Use a classic token or **Sign in with GitHub** for them.

With a token, the access switches are hidden: the token's own scopes or permissions decide what Macro Deck can
do.

| Feature | Classic token scope | Fine-grained token permission |
| --- | --- | --- |
| Your profile, contributions, review requests from your teams | `read:user`, `read:org` | none beyond read access to the repositories |
| Notifications and **Mark notifications as read** | `notifications` | not available |
| Public repositories | none | Metadata |
| Private repositories | `repo` | Metadata, plus read access for what you use: Contents, Issues, Pull requests, Actions, Deployments, Commit statuses |
| **Create issue** | `repo` | Issues (read and write) |
| **Trigger workflow**, **Re-run workflow run**, **Re-run failed jobs**, **Cancel workflow run** | `repo` | Actions (read and write) |
| Security alerts | `security_events`, or `repo` | Dependabot alerts, Code scanning alerts, Secret scanning alerts (read) |
| Projects | `read:project` | Projects (read) |
| Repository traffic | `repo` and push access to the repository | Administration (read) |

GitHub's own documentation lists the exact
[scopes](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/scopes-for-oauth-apps) and
[fine-grained permissions](https://docs.github.com/en/rest/authentication/permissions-required-for-fine-grained-personal-access-tokens)
each request needs.

### What Macro Deck may access

When you sign in with GitHub, Macro Deck always asks for `read:user`, `read:org` and `notifications`, and asks
for more only for the switches you turn on:

| Switch | What it allows | Scope requested |
| --- | --- | --- |
| **Private repositories** | Read private repositories as well as public ones | `repo` |
| **Actions that change GitHub** | Create issues and start, rerun and cancel workflow runs | `repo` |
| **Security alerts** | Read Dependabot, code scanning and secret scanning alerts | `security_events`, already part of `repo` |
| **Projects** | Read GitHub Projects | `read:project` |

GitHub only offers the `repo` scope for creating issues in private repositories and for starting, rerunning or
cancelling workflow runs, so **Actions that change GitHub** requests `repo` even when **Private repositories**
is off, and with it read access to your private repositories. Without both switches, Macro Deck can only read
public repositories.

A widget or variable that needs access you did not allow says that the token does not have permission and
asks you to allow the missing access. To change the switches, set the configuration up again and choose **Sign in with GitHub**, which
requests the new access. For a token, change its scopes or permissions on GitHub instead.

### GitHub Enterprise Server

Open the advanced settings of the first step:

- **GitHub Enterprise Server address**: the address of your server, for example `https://github.example.com`.
  Leave it empty for github.com. The address must use `https`; Macro Deck refuses plain `http` because the
  token is sent to that server. Only a server running on the same computer as Macro Deck may use `http`.
- **OAuth app client ID**: to **Sign in with GitHub** on GitHub Enterprise Server, register an OAuth app on
  your server, turn on device flow for it and enter its client ID here. Macro Deck's own app only exists on
  github.com. Alternatively, use a personal access token from your server and leave the client ID empty.

On github.com you can also enter the client ID of an OAuth app of your own instead of Macro Deck's.

Macro Deck checks the token with GitHub before it continues and tells you when GitHub rejects it or the server
cannot be reached. The token is stored encrypted on the computer Macro Deck runs on.

## Several accounts

Each configuration is one GitHub account, for example a personal account and a work account on GitHub
Enterprise Server. Every widget and action has an **Account** field; left empty, it uses the first account.
Every trigger has an **Account** field too; left empty, it reacts to every account.

**Integrations** shows for each account whether it is connected. When GitHub rejects the token, for example
because it expired or was revoked, the account shows that it needs to be set up again and its widgets ask you to
sign in to GitHub again.

## Watched repositories and workflows

The second step, **Repositories and workflows**, chooses what variables and triggers follow. You can change it
later by setting the configuration up again:

- **Watched repositories**: repositories in the form `owner/name`. Each one gets its own
  [variables](#variables), and triggers without a repository of their own react to these repositories.
- **Watched workflows**: a **Repository** and a **Workflow**, the workflow file name such as `ci.yml` or its ID.
  Each one gets variables for its latest run, and the workflow run triggers follow it.
- **Update frequency** under the advanced settings: see [How often Macro Deck asks GitHub](#how-often-macro-deck-asks-github).

Widgets do not need watched repositories: each widget names its own repositories in its settings.

## Examples

### Start a deployment with one press

1. Connect the account with **Actions that change GitHub** turned on.
2. Add an **Action Button** with the action **Trigger workflow**.
3. Enter the **Repository**, pick the **Workflow** and, if it has inputs, enter them as **Workflow inputs**,
   for example `{"environment": "staging"}`.

The workflow must support manual runs.

### Show your review requests and open them

1. Add an **Action Button** with the label `{{ vars.github_work_review_requests }} reviews`, with your own
   configuration name in place of `work`.
2. Give it the action **Open review queue**. A press opens every pull request that waits for your review.

### Get told when a build fails

1. Create an [automation](/guide/automations/) with the event **Workflow run failed**.
2. Enter the **Repository** and, optionally, the **Workflow** and **Branch** to watch.
3. Add **Show Macro Deck notification** with the **Title** `{{ event.workflowName }} failed` and the
   **Message** `{{ event.repository }} on {{ event.branch }}`.

### Show the result of the latest CI run

1. Add the workflow under **Watched workflows**, see
   [Watched repositories and workflows](#watched-repositories-and-workflows).
2. Use a label such as `{{ vars.github_work_workflow_hello_world_ci_conclusion }}`. The **Variables** page lists
   the exact name. It shows `success` or `failure`, and nothing while the run is going.
3. To color the button instead, give it states with **State mapping** on that variable, see
   [Button states](/guide/actions/#button-states).

## The widgets

Every GitHub widget has the **Account**, **Title** and **Accent color** settings and the usual appearance
settings. Small widgets show a count or the main value; larger ones add a list or a chart. Pressing a row
opens that item on GitHub, and pressing the title or the count opens the matching page, in the default browser
of the computer Macro Deck runs on, not on the phone or tablet you pressed it on. While the computer is locked,
nothing opens and the widget says so.

Fields that take repositories accept `owner/name`, and most also a repository's GitHub address. When GitHub
cannot be reached, a widget keeps showing its last data with a warning sign next to its title.

Some widgets count from a list GitHub hands out page by page. Macro Deck reads up to 100 notifications, 500
security alerts per tool and 500 project items. When there are more, the count shows the number it read
followed by a plus sign, for example **500+**.

### GitHub activity

Your contributions as a heatmap, with the total and the current and longest streak. Under **User**, enter
another GitHub user name to show that user's public activity, and choose the **Time range**: **Last month**,
**Last 3 months**, **Last 6 months** or **Last 12 months**. Pressing it opens the profile.

### GitHub issues

Counts and lists open issues. Choose under **Display** whether it shows the **Count**, the **List** or **Count
and list**, and filter by **Repositories**, **Organization**, **Assignee**, **Author**, **Labels** and
**Milestone**. Without any filter, it shows the issues assigned to you. **Sort by** orders the list and
**Details** chooses what each row shows: number, repository, labels and assignee.

### GitHub pull requests

Counts and lists open pull requests with their review state, checks, merge conflicts and drafts. It has the
same display, repository, author, label and sort settings as the issues widget, plus **Reviewed by**, **Drafts**
(**Include drafts**, **Only drafts**, **Hide drafts**) and **CI status**. Turn on **Only my review requests**
to show the pull requests across all repositories that wait for a review from this account or one of its teams.
Without any filter, it shows your own pull requests.

### GitHub Actions

The latest run of up to four workflows, with its status and the results of the last 10 runs. Enter one
workflow per line under **Workflows**: `owner/name`, optionally followed by `:` and the workflow file and `@`
and the branch, for example `octocat/hello-world:ci.yml@main`. Pressing a workflow opens its latest run.

### GitHub notifications

Counts and lists your unread notifications. Pressing a notification opens it and marks it as read; **Mark all as
read** marks every shown notification as read. It sits beside the number of unread notifications or, when that is
too narrow, below it; when even that does not fit, as in most tiles one cell wide, it is a check mark. **Repository**
limits it to one repository and **Reasons** to notifications for those reasons, for example **Review requested** or
**Mention**. It needs a classic token or **Sign in with GitHub**.

### GitHub repository

Stars, forks, watchers, open issues, open pull requests, the latest release and its downloads for one
repository. **Shown values** chooses which numbers appear; a widget one cell in size shows the first one.
Pressing the release or downloads opens the release, any other value the repository.

### GitHub commits

Commit activity of a repository as bars and its latest commits. **Branch** chooses the branch, the default
branch when empty. **Period** is **7 days** or **14 days**, a bar per day from the latest 100 commits, or **8
weeks**, **12 weeks** or **26 weeks**, a bar per week. The weekly bars always count the default branch, and
GitHub may take a moment to prepare them for a repository it has not counted recently.

### GitHub activity feed

Recent activity in one or more repositories: issues, pull requests, comments and reviews, pushes, releases and
other activity. **Activity** chooses which kinds to show.

### GitHub releases

The latest release of each repository with its download count. Turn on **Include pre-releases** to show a
newer pre-release instead of the latest full release.

### GitHub deployments

The latest deployment of each environment of a repository and its state, such as **Deployed**, **Failed** or
**In progress**. **Environment** limits it to one environment. Pressing a deployment opens its log, or the
deployments page.

### GitHub security alerts

Open Dependabot, code scanning and secret scanning alerts of one or more repositories, counted and listed by
severity. **Alert types** and **Severities** filter them; secret scanning alerts have no severity and count as
**Other**. Each kind of alert has to be turned on for the repository on GitHub, and reading them needs the
**Security alerts** access. A widget for a single repository opens its security page.

### Branch status

How many commits a **Branch** is ahead of and behind its **Base branch**, the repository's default branch
when empty, with its latest commit and whether its checks pass. Pressing it opens the comparison on GitHub.

### Milestone

The progress of a milestone, its due date and the open issues left. Enter the milestone's title under
**Milestone**, or leave it empty for the open milestone that is due next.

### Project

The items of a GitHub project grouped by status, with the progress. **Owner** is the user or organization that
owns the project, the account itself when empty, and **Project number** the number in the project's address.
**Listed status** chooses which status's items are listed and **Done status** which status counts as done.
It needs the **Projects** access.

### Repository traffic

Views and clones of a repository over the last 14 days as a chart, with unique visitors and cloners. **Chart**
chooses which numbers the chart shows. GitHub only gives traffic to accounts with push access to the
repository, and to a token with the `repo` scope: with **Sign in with GitHub**, turn on **Private repositories**
or **Actions that change GitHub**. Pressing it opens the traffic page.

### GitHub Status

Whether GitHub is running normally, which services are affected and any open incidents, from
[githubstatus.com](https://www.githubstatus.com/). It needs no account and always shows github.com, also when
your accounts are on GitHub Enterprise Server. Pressing it opens the incident or the status page.

## Actions

Every action has an **Account** field; left empty, it uses the first account. **Repository** takes
`owner/name` and offers your watched repositories, and **Workflow** offers the workflows of the chosen
repository.

| Action | What it does | Settings |
| --- | --- | --- |
| Open repository | Opens a repository | Repository |
| Open issue list | Opens the issues of a repository or organization | Look in, Repository or Organization, State, Assignee, Author, Labels, Milestone |
| Open pull request list | Opens the open pull requests of a repository or organization | Look in, Repository or Organization, Author, Reviewer, Labels, Drafts |
| Open review queue | Opens every open pull request that asks for your review | none |
| Open notifications | Opens your notifications | Repository (optional) |
| Open latest release | Opens the newest release | Repository, Include pre-releases |
| Open latest workflow run | Opens the newest run | Repository, Workflow, Branch |
| Open GitHub Project | Opens a project by its number | Owner type, Owner, Project number |
| Create issue | Creates an issue | Repository, Title, Description, Labels, Assignees, Store result in variable, Value to store |
| Trigger workflow | Starts a workflow that supports manual runs | Repository, Workflow, Branch or tag, Workflow inputs |
| Re-run workflow run | Runs all jobs of a run again | Repository, Workflow run, Run ID or Workflow and Branch |
| Re-run failed jobs | Runs only the failed jobs of a run again | as above |
| Cancel workflow run | Cancels a queued or running run | as above |
| Mark notifications as read | Marks notifications as read | Notifications: All notifications, One repository or One thread, Thread ID |
| Refresh GitHub data | Asks GitHub for the account's data right away | Data |

In the assignee, author and reviewer fields, `@me` stands for the account itself. **Workflow inputs** of
**Trigger workflow** is a JSON object such as `{"environment": "staging"}`; leave **Branch or tag** empty for
the default branch. **Workflow run** of the rerun and cancel actions is **Latest run**, optionally of one
workflow or branch, or **Run by ID**, the number at the end of the run's address. The rerun actions always
take the newest run and never fall back to an older one: if it is still queued or running, or **Rerun failed
jobs** finds no failed jobs in it, the action says so and does nothing. **Cancel workflow run** takes the
newest queued or running run. **Create issue** can store
the new issue's link or number in a user variable. The **Thread ID** of a notification comes from the **New
notification** trigger.

**Create issue**, the workflow actions and **Mark notifications as read** change GitHub. Creating issues and
the workflow actions need the `repo` scope, so connect the account with **Actions that change GitHub** turned
on; otherwise GitHub refuses them and the action says so. The actions that open pages work like the widgets:
on the Macro Deck computer, only right after a press.

## Variables

Every account has its own variables, named after its configuration name, for example
`github_work_unread_notifications` for a configuration called `Work`. Renaming the configuration later keeps
the names. Watched repositories add `_repo_<repository>`, with `owner/name` written as `owner_name`, and
watched workflows `_workflow_<repository name>_<workflow file>`, for example
`github_work_repo_octocat_hello_world_stars` and `github_work_workflow_hello_world_ci_status`. Very long names
are shortened and repeated ones get `_2`; the **Variables** page shows the exact names.

| Variable | Contains |
| --- | --- |
| `github_<account>_unread_notifications` | Unread notifications |
| `github_<account>_assigned_issues` | Open issues assigned to you |
| `github_<account>_open_pull_requests` | Your open pull requests |
| `github_<account>_review_requests` | Open pull requests waiting for your review |
| `github_<account>_contributions_today` | Your contributions today |
| `github_<account>_current_streak`, `…_longest_streak` | Your current and longest contribution streak of the last year, in days |
| `…_repo_<repository>_stars`, `_forks`, `_watchers` | Stars, forks and watchers of the repository |
| `…_repo_<repository>_open_issues`, `_open_pull_requests` | Its open issues and open pull requests |
| `…_repo_<repository>_release_tag`, `_release_downloads` | The tag of its latest release and that release's downloads; empty and `0` without a release |
| `…_repo_<repository>_security_alerts` | Its open security alerts of every kind Macro Deck can read |
| `…_repo_<repository>_deployment_status` | The state of its latest deployment, such as `success`, `failure` or `in_progress` |
| `…_repo_<repository>_milestone_progress` | The closed issues of its open milestone due next, in percent |
| `…_workflow_<workflow>_status` | The status of the latest run: `queued`, `in_progress` or `completed` |
| `…_workflow_<workflow>_conclusion` | Its result, such as `success`, `failure` or `cancelled`; empty while it runs |
| `…_workflow_<workflow>_duration` | Seconds from the start of the latest run to its last update on GitHub |

A variable is unavailable while the account lacks the access it needs, for example notifications with a
fine-grained token. When GitHub cannot be reached, variables keep their last value. Variables of repositories
and workflows you stop watching are removed. See [Variables](/guide/variables/) for how to use them.

## Triggers

The GitHub events start [automations](/guide/automations/) and event triggers. Each one
has an **Account** field; left empty, it reacts to every account. Each payload carries the account and its
login.

| Event | When it fires | Settings | What it carries |
| --- | --- | --- | --- |
| New issue | Someone opened an issue | Repository | Repository, number, title, link, author, time |
| Issue assigned | An issue was assigned to someone | Repository, Assignee | Repository, number, title, link, assignee, done by, time |
| Issue closed | Someone closed an issue | Repository | Repository, number, title, link, done by, time |
| New pull request | Someone opened a pull request | Repository | Repository, number, title, link, author, time |
| Review requested | Someone asked the account to review a pull request | Repository | Repository, number, title, link, author, done by, time |
| Pull request merged | A pull request was merged | Repository | Repository, number, title, link, author, source and target branch, time |
| Workflow run started | A run, or a new attempt of one, started | Repository, Workflow, Branch | Repository, workflow, workflow name, run ID, run number, attempt, branch, triggered by, done by, status, result, link, time |
| Workflow run completed | A run finished, whatever its result | as above | as above |
| Workflow run failed | A run finished with a failure, a timeout or a startup failure | as above | as above |
| New notification | An unread notification arrived or got new activity | Repository | Repository, thread ID, title, type, reason, link, time |
| New release | A release was published; drafts are ignored | Repository, Release type | Repository, tag, name, release type, author, link, time |
| Deployment status changed | The latest deployment of an environment reported a new status | Repository, Environment | Repository, environment, state, previous state, description, ref, commit, done by, link, time |
| New security alert | Dependabot, code scanning or secret scanning raised an alert | Repository, Tool | Repository, tool, number, severity, summary, package, link, time |
| GitHub status changed | A GitHub service changed its status, or an incident was opened, updated or resolved | Kind | Kind, name, status, previous status, impact, overall status, description, link |

Which repositories a trigger follows:

- With a **Repository**, it follows that repository. A variable in this field works too, and the trigger
  switches when the variable changes.
- Without one, it follows the account's [watched repositories](#watched-repositories-and-workflows), and the
  workflow run events also the watched workflows. An account without watched repositories then only reacts to
  what concerns the account itself: **New notification**, **Review requested**, and **Issue assigned** for
  issues assigned to the account. The other events never fire for it.
- **New notification** and **Review requested** always look at the account, across all repositories, and
  **Repository** only narrows them down.

Things that already existed when Macro Deck started, or when you added the trigger, never fire it: an issue
opened yesterday is not reported as new, and a run that was already in progress only fires **Workflow run
completed** when it ends. Something that happened while GitHub could not be reached fires once GitHub answers
again, as long as it is still among the latest items GitHub returns. **GitHub status changed** follows
github.com only.

Workflow runs are checked once per refresh interval. A run that starts and finishes between two checks fires
**Workflow run started** and then **Workflow run completed**. A rerun of an old run that someone started on
github.com and that finishes within one refresh interval may be missed; reruns started with Macro Deck's own
actions are followed until they finish.

## How often Macro Deck asks GitHub

Macro Deck only asks for data that a widget on screen, a variable or a trigger uses, and widgets, variables
and triggers that need the same data share one request. Each kind of data has its own interval:

| Data | Every |
| --- | --- |
| Notifications | minute, or longer when GitHub asks for it |
| Issues, pull requests, searches, workflow runs, branch comparisons and checks | 2 minutes |
| Repository details, releases, commits, activity feeds, deployments | 5 minutes |
| Contributions, traffic, security alerts, projects, milestones, weekly commit activity, the account itself | 15 minutes |
| GitHub Status | 5 minutes, only while a GitHub Status widget or trigger is in use |

**Update frequency** in the advanced settings of the second step multiplies these intervals: **Normal**,
**Half as often** or **A quarter as often**. Choose a slower one when many widgets share one account. GitHub
Status is not affected. **Refresh GitHub data** asks right away, and so does every action that changes
something.

Macro Deck sends conditional requests, so GitHub answers "nothing changed" without the data when nothing did;
GitHub does not count these answers against the
[rate limit](https://docs.github.com/en/rest/using-the-rest-api/rate-limits-for-the-rest-api). When GitHub
reports that the rate limit is reached, Macro Deck waits as long as GitHub says and then continues by itself;
GitHub's REST, search and GraphQL limits are counted separately, so reaching one does not stop the others.
When GitHub cannot be reached, Macro Deck tries again after a minute. Meanwhile widgets keep their last data
with a warning sign, and variables their last value.

## Privacy

Macro Deck contacts:

- `api.github.com`, or your GitHub Enterprise Server, for the data of your widgets, variables and triggers and
  for the actions, with the account's token.
- `github.com`, or your server, to sign in with GitHub.
- `www.githubstatus.com` for the GitHub Status widget and trigger, without any account data.

The token is stored encrypted on the computer Macro Deck runs on. Once stored, it is never sent to the deck,
the desktop app or a browser, and never appears in variables, trigger payloads or action results. Pages you open from a
widget or action open in the browser of the Macro Deck computer.
